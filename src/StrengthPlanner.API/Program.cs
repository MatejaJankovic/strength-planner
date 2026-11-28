using System.Text;
using System.Reflection;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using StrengthPlanner.API.Security;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Infrastructure;
using StrengthPlanner.Infrastructure.Authentication;
using StrengthPlanner.Infrastructure.Mail;
using StrengthPlanner.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Kestrel ne objavljuje svoje ime.
//
// "Server: Kestrel" na svakom odgovoru je besplatan podatak napadaču o tome šta se traži i
// koje ranjivosti okvira ima smisla probati. nginx isto krije svoju verziju
// (server_tokens off), pa je ovo isti potez na drugom kraju.
// ---------------------------------------------------------------------------
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// ---------------------------------------------------------------------------
// TLS iza proxy-ja.
//
// U kontejneru API sluša čist HTTP, a TLS se prekida ispred njega, pa preusmeravanje ovde
// ne sme da bude podrazumevano — bez proxy-ja bi napravilo petlju. Uključuje se
// konfiguracijom (`Security__RequireHttps=true`) kada TLS zaista postoji, i tek tada ima
// smisla i HSTS.
//
// Šemu pravog zahteva čita iz X-Forwarded-Proto, koji se obrađuje niže i to samo sa
// privatnih adresa.
// ---------------------------------------------------------------------------
var requireHttps = builder.Configuration.GetValue("Security:RequireHttps", defaultValue: false);

if (requireHttps)
{
    // Godinu dana, jer kraći rok znači da prvi zahtev posle isteka opet sme preko HTTP-a.
    builder.Services.AddHsts(options =>
    {
        options.MaxAge = TimeSpan.FromDays(365);
        options.IncludeSubDomains = true;
    });

    // Port se MORA reći. Preusmeravanje ga inače traži među adresama na kojima sluša
    // Kestrel, a on iza proxy-ja sluša samo čist HTTP — pa middleware ne nađe nijedan,
    // zapiše „Failed to determine the https port for redirect" i propusti zahtev dalje.
    // Izmereno: bez ovoga je zahtev preko HTTP-a vraćao 401 umesto preusmeravanja.
    builder.Services.AddHttpsRedirection(options =>
    {
        options.HttpsPort = builder.Configuration.GetValue("Security:HttpsPort", defaultValue: 443);
    });
}

// ---------------------------------------------------------------------------
// CORS: Angular dev server (radi se kasnije) sme da poziva ovaj API.
// ---------------------------------------------------------------------------
const string AllowAngular = "AllowAngular";
const string AuthRateLimitPolicy = "auth";
const string RegistrationRateLimitPolicy = "registration";
const string SessionRateLimitPolicy = "session";
const string RecoveryRateLimitPolicy = "recovery";

// Zahtev bez adrese pošiljaoca ne sme da deli budžet sa svima ostalima; preko TCP-a se
// ne dešava, ali ime govori šta je u pitanju ako se ikad desi.
const string UnknownClientPartition = "unknown-client";
builder.Services.AddCors(options =>
{
    options.AddPolicy(AllowAngular, policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

// ---------------------------------------------------------------------------
// MVC kontroleri + Swagger/OpenAPI (sa JWT "Authorize" dugmetom).
// ---------------------------------------------------------------------------
builder.Services.AddProblemDetails();

// ---------------------------------------------------------------------------
// Ograničenje broja zahteva na auth rutama.
//
// Zaključavanje naloga iz Identity-ja štiti JEDAN nalog. Ovo pokriva ono što ono ne
// pokriva: probanje iste lozinke preko mnogo naloga i spam registracije, gde svaki
// pokušaj troši PBKDF2 heširanje.
//
// Ne pokriva doradu zaključavanja pojedinačnog naloga (postepeno usporavanje ili brojač
// po paru nalog/IP); ona je navedena u docs/security.md, „Šta ostaje otvoreno".
// ---------------------------------------------------------------------------
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(AuthRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            // Prava adresa klijenta iza nginx-a, jer se prosleđena zaglavlja obrađuju
            // niže — ali samo kada dolaze sa poznate, interne adrese.
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString()
                          ?? UnknownClientPartition,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // Registracija dobija svoju, mnogo užu granicu.
    //
    // Zajednička auth granica (20/min) je postavljena tako da prijava ostane upotrebljiva i
    // kada nekoliko ljudi deli izlaznu adresu. Za registraciju je to previše: nalog se pravi
    // jednom, a dvadeset naloga u minutu je isključivo automat. Bez ovoga se baza puni
    // praznim nalozima, i to je jedini deo aplikacije gde neko ko nije prijavljen može da
    // pravi zapise.
    //
    // Ovo je i jedina odbrana od automata koja ne traži treću stranu: CAPTCHA bi značila
    // slanje IP adrese korisnika Google-u ili Cloudflare-u pri svakoj registraciji, i
    // rupu u CSP-u za njihove skripte.
    options.AddPolicy(RegistrationRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString()
                          ?? UnknownClientPartition,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromHours(1),
                QueueLimit = 0
            }));

    // Zahtev za poruku šalje poštu, pa je najuži posle registracije. Po nalogu i ukupno dnevno to
    // dodatno ograničava AccountMailThrottle, jer zahtevi mogu da stižu sa mnogo adresa.
    options.AddPolicy(RecoveryRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString()
                          ?? UnknownClientPartition,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0
            }));

    // Obnavljanje i odjava ne pogađaju ništa: token ima 256 nasumičnih bita. Granica je tu
    // samo protiv zatrpavanja, i šira je od auth granice jer svaki uređaj obnavlja prijavu
    // jednom na sat, a više njih deli izlaznu adresu.
    options.AddPolicy(SessionRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString()
                          ?? UnknownClientPartition,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // Podrazumevani 429 nema telo, pa frontend ne ume da ga razlikuje od greške u
    // podacima i prikaže „proveri podatke" korisniku koji je samo prebrzo kliktao.
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

        var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? (int)retryAfter.TotalSeconds
            : 60;
        context.HttpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString();

        await context.HttpContext.Response.WriteAsJsonAsync(
            new { errors = new[] { $"Previše pokušaja. Sačekaj {retryAfterSeconds} sekundi pa probaj ponovo." } },
            cancellationToken);
    };
});

builder.Services.AddControllers();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var problemDetails = new ValidationProblemDetails(context.ModelState)
        {
            Title = "Model validation failed.",
            Detail = "One or more request fields are invalid.",
            Status = StatusCodes.Status400BadRequest,
            Instance = context.HttpContext.Request.Path
        };

        return new BadRequestObjectResult(problemDetails)
        {
            ContentTypes = { "application/problem+json" }
        };
    };
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }

    var scheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Unesi JWT ovako:  Bearer {token}",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference
        {
            Type = ReferenceType.SecurityScheme,
            Id = JwtBearerDefaults.AuthenticationScheme
        }
    };
    options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, scheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement { { scheme, Array.Empty<string>() } });
});

// ---------------------------------------------------------------------------
// Identitet zahteva, dostupan i sloju podataka.
//
// AppDbContext preko ovoga ograničava svaki upit nad korisničkim podacima na vlasnika,
// pa upit koji zaboravi uslov po userId vrati prazno umesto tuđih redova. Vrednost dolazi
// iz `sub` claim-a već validiranog tokena — nikada iz tela zahteva, rute ili query stringa.
// ---------------------------------------------------------------------------
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
builder.Services.AddScoped<AccessTokenCheck>();
builder.Services.Configure<PrivacySettings>(builder.Configuration.GetSection(PrivacySettings.SectionName));

// ---------------------------------------------------------------------------
// Infrastruktura: EF Core (PostgreSQL / Npgsql), Identity, auth servisi.
// ---------------------------------------------------------------------------
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAccountMail(builder.Configuration, builder.Environment.IsDevelopment());

// ---------------------------------------------------------------------------
// Ključevi kojima su zaštićeni linkovi iz poruka.
//
// U kontejneru bi bez trajnog foldera nestali sa svakom novom verzijom, pa bi svaki poslat link
// prestao da važi. Namerno nisu u bazi: ležali bi nešifrovani u svakoj kopiji, i sa kopijom baze bi
// se mogao napraviti link za tuđu lozinku. Gubitak ključeva košta samo linkove mlađe od dana.
// ---------------------------------------------------------------------------
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("StrengthPlanner");
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

// ---------------------------------------------------------------------------
// Autentifikacija: JWT bearer (validacija tokena koje pravi Infrastructure).
// ---------------------------------------------------------------------------
var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
    ?? throw new InvalidOperationException("Jwt sekcija nije podešena u konfiguraciji.");

// Fail-fast na ključu. Dužina se traži u SVIM okruženjima: HS256 ispod 256 bita nije
// potpis nego ukras, a prazan ključ je ranije padao tek pri prvom izdavanju tokena, uz
// poruku iz koje se nije videlo šta nedostaje.
var jwtKey = jwtSettings.Key ?? string.Empty;

if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException(
        "Jwt:Key nije podešen ili je kraći od 32 bajta. U razvoju ga postavi kroz "
        + "user-secrets, u ostalim okruženjima kroz environment varijablu Jwt__Key.");
}

// Placeholder vrednosti se odbijaju samo van Development-a — pokrivaju ključeve iz
// .env.example i docker-compose.yml, koji su namerno prepoznatljivi.
if (!builder.Environment.IsDevelopment())
{
    string[] placeholderMarkers = { "change-me", "dev-only", "replace", "do-not-use", "example", "sample" };
    var looksLikePlaceholder = placeholderMarkers.Any(
        marker => jwtKey.Contains(marker, StringComparison.OrdinalIgnoreCase));

    if (looksLikePlaceholder)
    {
        throw new InvalidOperationException(
            "Jwt:Key liči na placeholder vrednost. Prosledi pravi, nasumičan ključ "
            + "kroz environment varijable ili tajne.");
    }
}

builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false; // zadrži "sub"/"email" claim-ove kakvi jesu
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };

        // Potpis i rok ne vide ni odjavu ni promenu lozinke; to proverava AccessTokenCheck.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var check = context.HttpContext.RequestServices.GetRequiredService<AccessTokenCheck>();
                var refusal = await check.RefusalAsync(context.Principal, context.HttpContext.RequestAborted);

                if (refusal is not null)
                {
                    context.Fail(refusal);
                }
            }
        };
    });

// Globalno: svi endpoint-i traže autentifikaciju osim onih sa [AllowAnonymous].
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

var app = builder.Build();

// Folder u koji se ne može pisati mora da zaustavi pokretanje, a ne da se vidi tek kada poruka ne stigne.
app.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("startup").Protect("probe");

// ---------------------------------------------------------------------------
// Startup: primeni migracije (uz retry dok baza ne postane dostupna) pa seed.
// Radi se UVEK (ne samo u Development-u) da bi "docker compose up" sam
// provizionisao šemu i ubacio seed podatke pri prvom pokretanju.
// ---------------------------------------------------------------------------
await app.Services.ApplyMigrationsAsync();
await DbSeeder.SeedAsync(app.Services);

// ---------------------------------------------------------------------------
// Prosleđena zaglavlja — MORAJU prva, da bi sve ispod videlo pravu adresu i šemu.
//
// Iza nginx-a izvorna adresa klijenta postoji samo u X-Forwarded-For; bez ovoga bi
// ograničenje broja zahteva sve brojalo kao da dolazi sa jedne adrese — proxy-jeve.
//
// Zaglavlje se uzima u obzir SAMO kada zahtev stiže sa privatne adrese, dakle iz iste
// Docker mreže u kojoj je nginx. Ranije su liste poverenja bile ispražnjene, što u
// ASP.NET-u znači „veruj svakome": ko god dođe direktno do API-ja mogao je sam da
// postavi X-Forwarded-For i za svaki zahtev dobije svoju particiju, čime bi ograničenje
// prestalo da postoji.
// ---------------------------------------------------------------------------
// Broj proxy-ja koje treba proći unazad da bi se stiglo do prave adrese klijenta.
//
// Bez TLS-a je lanac klijent → nginx → API, dakle jedan. Sa docker-compose.tls.yml ispred
// dolazi i Caddy, pa ih je dva: Caddy upiše klijenta u X-Forwarded-For, a nginx dopiše
// Caddy-jevu adresu. Sa vrednošću 1 bi se uzeo samo poslednji upis — Caddy — pa bi SVAKI
// korisnik dobio istu adresu, a ograničenja broja zahteva jednu zajedničku particiju:
// jedan posetilac bi iscrpeo registraciju za sve.
//
// Podešava se uz TLS, u istom fajlu koji taj drugi proxy i dodaje.
var forwardedHeaders = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    ForwardLimit = builder.Configuration.GetValue("Security:ProxyCount", defaultValue: 1)
};

forwardedHeaders.KnownNetworks.Clear();
forwardedHeaders.KnownProxies.Clear();

// Privatni opsezi (RFC 1918): tu žive Docker mreže u kojima stoji nginx.
//
// Petlja NIJE na spisku, i to je bitno. U razvoju API sluša direktno na localhost-u i
// pred njim nema nikakvog proxy-ja — kada bi se zaglavlju verovalo i odatle, svako bi
// mogao da za svaki zahtev pošalje drugu vrednost i dobije svoju particiju, pa bi
// ograničenje broja zahteva prestalo da postoji. Provereno: sa petljom na spisku 26
// zahteva sa različitim X-Forwarded-For prolazi bez ijednog 429.
//
// U Docker isporuci ovo ništa ne menja: saobraćaj sa host mašine stiže do kontejnera
// preko mosta (172.x), a ne sa 127.0.0.1.
foreach (var (prefix, length) in new (string Prefix, int Length)[]
         {
             ("10.0.0.0", 8),
             ("172.16.0.0", 12),
             ("192.168.0.0", 16)
         })
{
    forwardedHeaders.KnownNetworks.Add(
        new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse(prefix), length));
}

app.UseForwardedHeaders(forwardedHeaders);

// Zaglavlja idu odmah posle prosleđenih, pre svega ostalog: i odgovor iz rukovaoca
// greškama i onaj iz ograničenja broja zahteva moraju da ih ponesu.
app.UseApiSecurityHeaders();

// Jedno mesto za preusmeravanje, i u razvoju i u isporuci. Ranije je stajalo i ovde i u
// Development grani, pa su dva registrovanja govorila dve različite stvari o istoj odluci.
if (requireHttps)
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseExceptionHandler(exceptionHandlerApp =>
{
    exceptionHandlerApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var problemDetails = CreateProblemDetails(context, app.Environment.IsDevelopment(), exception);

        context.Response.StatusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsJsonAsync(problemDetails);
    });
});

// ---------------------------------------------------------------------------
// HTTP request pipeline.
// ---------------------------------------------------------------------------
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors(AllowAngular);

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

static ProblemDetails CreateProblemDetails(HttpContext context, bool includeDetails, Exception? exception)
{
    var (status, title) = exception switch
    {
        TrainingLogException { ErrorType: TrainingLogErrorType.Validation } => (StatusCodes.Status400BadRequest, "Validation failed."),
        MesocycleGenerationException => (StatusCodes.Status400BadRequest, "Mesocycle generation failed."),
        TrainingLogException { ErrorType: TrainingLogErrorType.NotFound } => (StatusCodes.Status404NotFound, "Resource was not found."),
        TrainingLogException { ErrorType: TrainingLogErrorType.Conflict } => (StatusCodes.Status409Conflict, "Request conflicts with current state."),
        UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Unauthorized."),
        ArgumentException => (StatusCodes.Status400BadRequest, "Invalid request."),
        _ => (StatusCodes.Status500InternalServerError, "Unexpected server error.")
    };

    return new ProblemDetails
    {
        Status = status,
        Title = title,
        Detail = includeDetails ? exception?.Message : title,
        Instance = context.Request.Path
    };
}
