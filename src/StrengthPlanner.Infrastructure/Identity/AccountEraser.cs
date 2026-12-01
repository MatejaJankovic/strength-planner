using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Identity;

/// <summary>
/// Removes an account and everything it owns, in one transaction. Used when the owner deletes the
/// account and when an address that was never confirmed expires.
///
/// The order follows the foreign keys:
///
/// 1. <b>Own templates</b> go first. Their items hold exercises through a restricting key, so the
///    account's own exercise cannot be deleted while a template exists.
/// 2. <b>The account</b> goes second. The cascades from <c>ApplicationUserConfiguration</c> take the
///    profile, the mesocycles with everything under them, the maximums, exercise settings, volume
///    landmarks and long-term plans, which also releases the restricting keys on exercises.
/// 3. <b>Own exercises</b> go last, when nothing refers to them.
///
/// <c>UserWorkoutTemplate</c> and <c>Exercise.CreatedByUserId</c> carry a bare Guid with no key to the
/// account, so no cascade reaches them. <c>AccountDeletionTests</c> holds this list complete, and
/// <c>deploy/delete-account.sql</c> follows the same order.
/// </summary>
public class AccountEraser
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;

    public AccountEraser(UserManager<ApplicationUser> userManager, AppDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task EraseAsync(ApplicationUser user, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        // Isti redosled kao svaka radnja nad nalogom: prvo nalog, pa ostalo. Brisanje ličnog šablona drži nalog
        // pa traži šablon; ovo je brisalo šablone pa tražilo nalog, i dva zahteva istog naloga bi čekala jedan
        // drugog dok baza jedan ne prekine.
        await AccountTrainingLock.AcquireAsync(_db, user.Id, cancellationToken);

        // Filteri vlasništva se ovde isključuju, a vlasnik se navodi izričito: nalog briše i pozadinski
        // posao, koji nema prijavljenog korisnika, pa bi filter sakrio baš redove koje treba obrisati.
        await _db.UserWorkoutTemplates
            .IgnoreQueryFilters()
            .Where(template => template.UserId == user.Id)
            .ExecuteDeleteAsync(cancellationToken);

        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
            throw new AuthException(result.Errors.Select(error => error.Description));

        await _db.Exercises
            .IgnoreQueryFilters()
            .Where(exercise => exercise.CreatedByUserId == user.Id)
            .ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }
}
