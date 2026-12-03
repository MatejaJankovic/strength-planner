using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Authentication;
using StrengthPlanner.Infrastructure.Exercises;
using StrengthPlanner.Infrastructure.Identity;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Notes;
using StrengthPlanner.Infrastructure.OneRepMax;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.Infrastructure.Privacy;
using StrengthPlanner.Infrastructure.Templates;
using StrengthPlanner.Infrastructure.TrainingLogs;

namespace StrengthPlanner.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registruje EF Core (PostgreSQL / Npgsql), ASP.NET Identity i auth servise.
    /// JWT bearer autentifikacija (validacija tokena) konfiguriše se u API/Program.cs.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' nije podešen.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddAccountIdentity();

        // JWT postavke + servisi.
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ILoginSessionService, LoginSessionService>();
        services.AddSingleton<PasswordGuessLimiter>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAccountRecoveryService, AccountRecoveryService>();
        services.Configure<PasskeySettings>(configuration.GetSection(PasskeySettings.SectionName));
        services.AddSingleton<PasskeyChallengeStore>();
        services.AddScoped<IPasskeyService, PasskeyService>();
        services.AddScoped<AccountEraser>();
        services.AddScoped<IDataExportService, DataExportService>();
        services.AddScoped<IExerciseService, ExerciseService>();
        services.AddScoped<ITemplateService, TemplateService>();
        services.AddScoped<ICustomTemplateService, CustomTemplateService>();
        services.AddScoped<IWorkoutTemplateResolver, WorkoutTemplateResolver>();
        services.AddScoped<IMesocycleGenerator, MesocycleGenerator>();
        services.AddScoped<IMesocycleService, MesocycleService>();
        services.AddScoped<IMacrocycleService, MacrocycleService>();
        services.AddScoped<IOneRepMaxService, OneRepMaxService>();
        services.AddScoped<ISetLogService, SetLogService>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<ISessionRevisionService, SessionRevisionService>();
        services.AddScoped<ITrainingHistoryService, TrainingHistoryService>();
        services.AddScoped<IExerciseSubstitutionService, ExerciseSubstitutionService>();
        services.AddScoped<IBlockEditService, BlockEditService>();
        services.AddScoped<IWorkoutNoteService, WorkoutNoteService>();
        services.AddScoped<VolumeLandmarkService>();
        services.AddScoped<WeeklyVolumeTargetResolver>();
        services.AddScoped<WeeklySetPlanner>();
        services.AddScoped<DeloadService>();
        services.AddScoped<IVolumeService, VolumeService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();

        return services;
    }
}
