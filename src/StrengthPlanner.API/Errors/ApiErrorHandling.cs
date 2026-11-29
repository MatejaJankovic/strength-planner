using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using StrengthPlanner.Application.Exceptions;

namespace StrengthPlanner.API.Errors;

/// <summary>
/// Izuzeci koji stignu do kraja zahteva, pretvoreni u odgovor.
///
/// Dve su vrste. Odbijanje je odgovor aplikacije na zahtev koji ne može da prođe (pravilo
/// treninga, nepostojeći zapis, sukob sa trenutnim stanjem): očekivano je, pa se beleži jednim
/// redom nivoa Information. Sve ostalo je greška i beleži se kao i do sada, sa celim tragom, pa i
/// odbijanje koje u sebi nosi drugi izuzetak: iza njega stoji kvar, na primer šablon čije vežbe
/// nisu u bazi.
/// Ranije je i odbijanje prolazilo kroz ASP.NET rukovalac greškama, koji svaki izuzetak zapiše
/// kao neobrađen, pa se prava greška nije razlikovala od običnog 404.
/// </summary>
public static class ApiErrorHandling
{
    private const string RefusalLogCategory = "StrengthPlanner.API.Refusals";

    public static IApplicationBuilder UseApiErrorHandling(this IApplicationBuilder app, bool includeDetails)
    {
        app.UseExceptionHandler(exceptionHandlerApp =>
        {
            exceptionHandlerApp.Run(async context =>
            {
                var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
                await WriteAsync(context, CreateProblemDetails(context, includeDetails, exception));
            });
        });

        var logger = app.ApplicationServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(RefusalLogCategory);

        // Posle rukovaoca greškama, dakle bliže kontroleru: odbijanje se ovde obradi i do njega
        // ne stigne.
        return app.Use(async (context, next) =>
        {
            try
            {
                await next();
            }
            catch (Exception refusal) when (IsRefusal(refusal) && !context.Response.HasStarted)
            {
                var problemDetails = CreateProblemDetails(context, includeDetails, refusal);

                // Razlog je jedino mesto na kom se u isporuci vidi zašto je odbijeno, jer ga
                // odgovor tada ne nosi. U poruci ume da stoji tekst koji je korisnik uneo, pa se
                // iz nje uklanjaju prelomi reda i upravljački znaci: njima bi mogao da napravi lažan
                // red ili da u terminalu sakrije prethodne.
                logger.LogInformation(
                    "{Method} {Path} refused with {Status}: {Reason}",
                    context.Request.Method,
                    context.Request.Path,
                    problemDetails.Status,
                    SingleLine(refusal.Message));

                context.Response.Clear();
                ForbidCaching(context.Response);
                await WriteAsync(context, problemDetails);
            }
        });
    }

    private static bool IsRefusal(Exception exception) =>
        exception is TrainingLogException or MesocycleGenerationException { InnerException: null };

    private static string SingleLine(string reason) =>
        new(reason.ReplaceLineEndings(" ").Select(character => char.IsControl(character) ? ' ' : character).ToArray());

    /// <summary>Ista zaglavlja koja na greške stavlja i ASP.NET rukovalac.</summary>
    private static void ForbidCaching(HttpResponse response)
    {
        response.Headers.CacheControl = "no-cache,no-store";
        response.Headers.Pragma = "no-cache";
        response.Headers.Expires = "-1";
    }

    private static ProblemDetails CreateProblemDetails(HttpContext context, bool includeDetails, Exception? exception)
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

    private static async Task WriteAsync(HttpContext context, ProblemDetails problemDetails)
    {
        context.Response.StatusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsJsonAsync(problemDetails);
    }
}
