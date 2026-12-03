using Microsoft.EntityFrameworkCore;

namespace StrengthPlanner.Infrastructure.Persistence;

/// <summary>
/// Makes the operations that rewrite an account's training wait for each other, one account at a
/// time.
///
/// Logging, changing and deleting a set take it too: a set must not slip in beside a completion that has already
/// counted the sets of the workout.
///
/// Finishing, skipping and correcting a workout, and resetting the volume limits, all read the
/// account's weeks and limits and write them back from what they read. Run side by side they
/// could add the same limit twice (the unique index then refused the whole completion), lose the
/// move one of the weeks made, or both miss that the week was now done. Adding, removing and
/// swapping an exercise, and recording or deleting a one-rep max, rewrite the plans of the
/// workouts still to come, which a completion rewrites too: side by side one of them failed on a
/// row that was gone, or the database aborted one to break a deadlock.
///
/// The lock is a row lock on the account, taken by an update that changes nothing and held until
/// the transaction ends. It has to be the first write of the transaction: taken later, two
/// requests could each hold a row the other one needs and wait for each other for good.
/// </summary>
internal static class AccountTrainingLock
{
    public static async Task AcquireAsync(AppDbContext db, Guid userId, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The training lock lasts as long as a transaction, and none is open.");
        }

        await db.Users
            .Where(user => user.Id == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(user => user.AccessFailedCount, user => user.AccessFailedCount),
                cancellationToken);
    }
}
