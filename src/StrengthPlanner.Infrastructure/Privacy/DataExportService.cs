using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Privacy;

/// <summary>
/// Collects an account's rows, table by table. Every query names the owner itself, on top of the ownership
/// filters of the model. A row of those tables is written with the values of its columns, so a new column
/// is exported without a change here. The account and the sign-ins are chosen field by field, and a new
/// table needs its own query: <c>DataExportServiceTests</c> fails until a new column or table is either in
/// the copy or named there as left out.
/// </summary>
public class DataExportService : IDataExportService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _clock;

    public DataExportService(AppDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<IReadOnlyDictionary<string, object>> ExportAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var account = await _db.Users.AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new
            {
                user.Id,
                user.Email,
                user.EmailConfirmed,
                user.EmailConfirmationRequestedAtUtc,
                user.PendingEmail,
                user.PendingEmailRequestedAtUtc,
                user.PrivacyConsentAtUtc,
                user.PrivacyPolicyVersion
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new AuthException("Korisnik ne postoji.");

        var export = new Dictionary<string, object>
        {
            ["exportedAtUtc"] = _clock.GetUtcNow().UtcDateTime,
            ["account"] = account,
            ["signIns"] = await _db.LoginSessions.AsNoTracking()
                .Where(session => session.UserId == userId)
                .Select(session => new { session.CreatedAtUtc, session.ExpiresAtUtc })
                .ToListAsync(cancellationToken),
            // Bez javnog ključa i potvrde uređaja: po njima se prijava proverava, kao po hešu lozinke.
            ["passkeys"] = (await _db.Set<IdentityUserPasskey<Guid>>().AsNoTracking()
                    .Where(passkey => passkey.UserId == userId)
                    .ToListAsync(cancellationToken))
                .Select(passkey => new
                {
                    passkey.Data.Name,
                    passkey.Data.CreatedAt,
                    passkey.Data.Transports,
                    passkey.Data.IsBackupEligible,
                    passkey.Data.IsBackedUp
                })
                .ToList()
        };

        async Task Add<TRow>(IQueryable<TRow> rows)
            where TRow : class
        {
            var found = await rows.AsNoTracking().ToListAsync(cancellationToken);
            export[typeof(TRow).Name] = found.Select(Columns).ToList();
        }

        await Add(_db.Profiles.Where(row => row.UserId == userId));
        await Add(_db.Macrocycles.Where(row => row.UserId == userId));
        await Add(_db.MacrocycleBlocks.Where(row => row.Macrocycle.UserId == userId));
        await Add(_db.Mesocycles.Where(row => row.UserId == userId));
        await Add(_db.TrainingWeeks.Where(row => row.Mesocycle.UserId == userId));
        await Add(_db.WorkoutSessions.Where(row => row.TrainingWeek.Mesocycle.UserId == userId));
        await Add(_db.ExercisePlans.Where(row => row.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId));
        await Add(_db.SetLogs.Where(row => row.ExercisePlan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId));
        await Add(_db.OneRepMaxRecords.Where(row => row.UserId == userId));
        await Add(_db.Exercises.Where(row => row.IsCustom && row.CreatedByUserId == userId));
        await Add(_db.ExerciseMuscles.Where(row => row.Exercise.IsCustom && row.Exercise.CreatedByUserId == userId));
        await Add(_db.UserExerciseSettings.Where(row => row.UserId == userId));
        await Add(_db.UserExerciseNotes.Where(row => row.UserId == userId));
        await Add(_db.UserVolumeLandmarks.Where(row => row.UserId == userId));
        await Add(_db.VolumeLandmarkChanges.Where(row => row.TrainingWeek.Mesocycle.UserId == userId));
        await Add(_db.UserWorkoutTemplates.Where(row => row.UserId == userId));
        await Add(_db.UserWorkoutTemplateDays.Where(row => row.UserWorkoutTemplate.UserId == userId));
        await Add(_db.UserWorkoutTemplateExercises.Where(
            row => row.UserWorkoutTemplateDay.UserWorkoutTemplate.UserId == userId));

        // Imena za oznake koje redovi nose; bez njih izvoz ne govori koja je vežba u kojoj seriji.
        export["exerciseNames"] = await _db.Exercises.AsNoTracking()
            .Where(row => !row.IsCustom || row.CreatedByUserId == userId)
            .Select(row => new { row.Id, row.Name })
            .ToListAsync(cancellationToken);
        export["muscleGroupNames"] = await _db.MuscleGroups.AsNoTracking()
            .Select(row => new { row.Id, row.Name })
            .ToListAsync(cancellationToken);

        return export;
    }

    /// <summary>The stored columns of a row, without the links to other rows.</summary>
    private Dictionary<string, object?> Columns<TRow>(TRow row)
        where TRow : class
    {
        return _db.Model.FindEntityType(typeof(TRow))!.GetProperties()
            .ToDictionary(property => property.Name, property => property.PropertyInfo!.GetValue(row));
    }
}
