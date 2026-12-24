using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Domain.Algorithms;

/// <summary>One stored one-rep max value, as the baseline rule sees it.</summary>
/// <param name="ValueKg">The value in kilograms.</param>
/// <param name="Source">Whether the lifter entered it or the system estimated it.</param>
/// <param name="RecordedAt">When it was written.</param>
/// <param name="ShownKg">What the screen shows for it, when that is not the value it is chosen by.</param>
public sealed record OneRepMaxSample(decimal ValueKg, OneRepMaxSource Source, DateTime RecordedAt, decimal? ShownKg = null);

/// <summary>
/// Which stored one-rep max the planner should start from.
///
/// The rule used to be "the best value in the last 56 days", on the grounds that the newest
/// record may come from a weak day. That holds as long as every record is trustworthy — but
/// a single optimistic RIR produces an estimate several percent above the rest, and "best"
/// then keeps that one number for eight weeks: it becomes the starting load of the next
/// block and the baseline for every periodized recompute.
///
/// Two corrections, both of them about a single record being able to speak for the window:
///
/// <list type="bullet">
/// <item>An <b>estimated</b> best standing more than
/// <see cref="TrainingConstants.OneRepMaxOutlierTolerance"/> above the next best is treated
/// as an outlier and the next best is used — but only once the window holds at least
/// <see cref="TrainingConstants.OneRepMaxOutlierMinSamples"/> values, because with two there
/// is nothing to corroborate and the rule would just take the lower one. A value the lifter
/// typed is never demoted: it is a statement, not a measurement.</item>
/// <item>A manually entered value supersedes everything older than it. It is a deliberate
/// statement about today, and it is the only way for the lifter to correct an inflated
/// estimate downward — under "best in the window" a lower manual value was simply
/// ignored.</item>
/// <item>Non-positive values are ignored entirely. Bodyweight exercises were logged at 0 kg
/// and every completed session wrote a 0 kg estimate, so such records exist in history; a
/// window holding one would otherwise hand the planner a target of 0 kg.</item>
/// </list>
/// </summary>
public static class OneRepMaxBaseline
{
    /// <summary>
    /// The value to plan from, or null when the window holds nothing usable.
    /// </summary>
    /// <param name="samples">Stored values for one exercise, in any order.</param>
    /// <param name="now">Reference point for the window; the domain never reads the clock.</param>
    /// <param name="lookbackDays">Width of the window in days.</param>
    /// <param name="allowStaleFallback">
    /// When the window is empty: true falls back to the newest sample ever (what generating a
    /// block needs, so a lifter returning after a pause keeps their loads), false returns
    /// null (what a mid-block recompute needs, where a months-old record is not evidence).
    /// </param>
    public static decimal? Select(
        IReadOnlyList<OneRepMaxSample> samples,
        DateTime now,
        int lookbackDays,
        bool allowStaleFallback)
    {
        ArgumentNullException.ThrowIfNull(samples);

        var ordered = Considered(samples, now, lookbackDays, allowStaleFallback)
            .OrderByDescending(sample => sample.ValueKg)
            .ToList();

        if (ordered.Count == 0)
        {
            return null;
        }

        var best = ordered[0];

        // Ručni unos se ne obara: vežbač je rekao koliko diže, a ne sistem procenio.
        if (best.Source == OneRepMaxSource.Manual
            || ordered.Count < TrainingConstants.OneRepMaxOutlierMinSamples)
        {
            return best.ValueKg;
        }

        var secondBest = ordered[1].ValueKg;

        return best.ValueKg > secondBest * (1 + TrainingConstants.OneRepMaxOutlierTolerance)
            ? secondBest
            : best.ValueKg;
    }

    /// <summary>
    /// The value of <see cref="Select"/>, or null when a workout since then said less. "Best in the window" alone cannot tell the
    /// two apart, and a value that is kept has to: otherwise the easy weeks of every block renew a maximum that is too high, and
    /// the heavy ones, which the lifter misses, never bring it down.
    /// </summary>
    public static decimal? SelectUndisputed(
        IReadOnlyList<OneRepMaxSample> samples,
        DateTime now,
        int lookbackDays,
        bool allowStaleFallback)
    {
        if (Select(samples, now, lookbackDays, allowStaleFallback) is not { } valueKg)
        {
            return null;
        }

        var considered = Considered(samples, now, lookbackDays, allowStaleFallback);
        var firstSaidAt = considered.Where(sample => sample.ValueKg >= valueKg).Min(sample => sample.RecordedAt);

        return considered.Any(sample => sample.RecordedAt > firstSaidAt && sample.ValueKg < valueKg) ? null : valueKg;
    }

    /// <summary>
    /// The samples the choice is made among: those in the window, since the newest typed value, or only the newest one ever
    /// when the window is empty and an old value is allowed.
    /// </summary>
    private static IReadOnlyList<OneRepMaxSample> Considered(
        IReadOnlyList<OneRepMaxSample> samples,
        DateTime now,
        int lookbackDays,
        bool allowStaleFallback)
    {
        // Zapis od 0 kg nije procena nego trag vežbe bez opterećenja; da je ovde, plan bi
        // dobio cilj od 0 kg.
        var usable = samples.Where(sample => sample.ValueKg > 0).ToList();
        var cutoff = now.AddDays(-lookbackDays);
        var inWindow = usable.Where(sample => sample.RecordedAt >= cutoff).ToList();

        if (inWindow.Count == 0)
        {
            return allowStaleFallback && usable.Count > 0 ? [usable.MaxBy(sample => sample.RecordedAt)!] : [];
        }

        var newestManual = inWindow
            .Where(sample => sample.Source == OneRepMaxSource.Manual)
            .Select(sample => (DateTime?)sample.RecordedAt)
            .DefaultIfEmpty(null)
            .Max();

        return newestManual is null
            ? inWindow
            : inWindow.Where(sample => sample.RecordedAt >= newestManual.Value).ToList();
    }

    /// <summary>
    /// Whether a sample lies outside the window, which for the sample <see cref="Select"/>
    /// picks means the stale fallback chose it: nothing newer existed.
    ///
    /// Generating a block keeps such a value on purpose, so a lifter returning after a pause
    /// does not start from empty loads. But it is a statement about the lifter as they were
    /// then, and how much strength is lost over a pause depends on its length and on training
    /// status (Bosquet et al. 2013), so no single percentage could be subtracted here. The
    /// value is kept and the lifter is told how old it is. A new record replaces it as the
    /// maximum and rewrites the week-one loads of sessions not yet touched
    /// (<see cref="GeneratedTarget"/>); after the first completed session with the exercise,
    /// its next load comes from that session.
    /// </summary>
    public static bool IsOutsideLookback(OneRepMaxSample sample, DateTime now, int lookbackDays)
    {
        ArgumentNullException.ThrowIfNull(sample);

        // Isti rez kao u Select: zapis tačno na granici je još u prozoru.
        return sample.RecordedAt < now.AddDays(-lookbackDays);
    }

    /// <summary>
    /// The sample the rule picks, rather than only its value, for screens that show the
    /// stored record itself.
    /// </summary>
    public static OneRepMaxSample? SelectSample(
        IReadOnlyList<OneRepMaxSample> samples,
        DateTime now,
        int lookbackDays,
        bool allowStaleFallback)
    {
        var value = Select(samples, now, lookbackDays, allowStaleFallback);

        if (value is null)
        {
            return null;
        }

        // Ista vrednost može da stoji u više zapisa: trening odrađen po planu zadržava maksimum iz koga je težina računata.
        // Prikazuje se onaj koji sam najviše pokazuje, da trening po planu ne spusti uneti maksimum na ekranu, a među
        // jednakima najsvežiji, jer je to datum koji korisnik vidi kao "kada".
        return Considered(samples, now, lookbackDays, allowStaleFallback)
            .Where(sample => sample.ValueKg == value.Value)
            .OrderByDescending(sample => sample.ShownKg ?? sample.ValueKg)
            .ThenByDescending(sample => sample.RecordedAt)
            .First();
    }
}
