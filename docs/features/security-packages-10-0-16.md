# Paketi na 10.0.16 i Dependabot za bezbednosna ažuriranja

## Šta je urađeno

- Svi `Microsoft.*` paketi i lokalni alat `dotnet-ef` su podignuti sa 10.0.15 na 10.0.16 (API, Infrastructure, testovi,
  `.config/dotnet-tools.json`).
- `Microsoft.Bcl.Cryptography` je dobio **direktnu** referencu 10.0.16 u `StrengthPlanner.Infrastructure.csproj`.
  Aplikacija ga ne koristi sama; povlači ga `Microsoft.IdentityModel.Tokens` 8.23.0 i traži 10.0.2. Direktna referenca
  podiže verziju za svaki projekat koji zavisi od Infrastructure (API i testovi). Kada `Microsoft.IdentityModel.Tokens`
  sam zatraži zakrpljenu verziju, referenca može da ode; komentar u `.csproj` to kaže.
- `npm audit fix`: `css-what` 8.0.0 → 8.1.0. To je razvojna zavisnost (koristi je alat za build), ne ide korisniku.
- `.github/dependabot.yml`: NuGet, npm i GitHub Actions, sa `open-pull-requests-limit: 0`. Tako nema redovnih PR-ova
  za svaku novu verziju, a bezbednosna ažuriranja i dalje otvaraju PR čim se pojavi advisory. Bezbednosna ažuriranja se
  uključuju u podešavanjima repozitorijuma (Settings → Advanced Security → Dependabot security updates); fajl samo
  kaže gde da se gleda.

## Zašto

CI korak `dotnet list package --vulnerable` je od 15. 12. crven. Advisory-ji koje je prijavljivao:

| Paket | Verzija | Ozbiljnost | Advisory |
| --- | --- | --- | --- |
| Microsoft.Extensions.Identity.Core | 10.0.15 | visoka | GHSA-fq9x-gv3c-8fxr |
| Microsoft.Bcl.Cryptography (posredno) | 10.0.2 | visoka | GHSA-jhxf-6qff-p2jg |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore, Microsoft.Extensions.Identity.Core | 10.0.15 | umerena | GHSA-47j5-f64q-w7xc |

Dependabot postoji zato što CI prijavljuje nalaz tek pri sledećem pokretanju, i samo onome ko ga pročita.

## Docker slike

Slike API-ja i weba imaju plutajuće oznake (`sdk:10.0`, `aspnet:10.0`, `node:24-alpine`, `nginx-unprivileged:1.30-alpine`),
pa ih Dependabot ne prati. Nova verzija runtime-a stiže kad se slika ponovo napravi sa `--pull` (uputstvo, korak 15).
Bez `--pull` Docker uzima sliku koja je već na serveru, pa runtime ostaje star.

## Provera

- `dotnet list package --vulnerable --include-transitive`: pre izmene 3 projekta sa ranjivim paketima, posle izmene nijedan.
- `npm audit`: pre izmene 1 umerena (css-what), posle 0.
- `dotnet build`, `dotnet test`, `npm run build` i klijentski testovi (690 od 690) prolaze.
- Ponašanje aplikacije se ne menja, pa provera kroz pregledač ovde ne bi ništa dokazala. Ono što izmena menja meri se
  komandama iznad.
