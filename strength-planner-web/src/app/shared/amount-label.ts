import { repRangeLabel } from './rep-range-label';

/** `ExerciseType.Timed` na serveru: propisuje se i upisuje trajanje u sekundama, a ne ponavljanja. */
export const TIMED = 'Timed';

/** Koliko je urađeno u seriji: „10“ ponavljanja, ili „45 s“ kad je vežba na vreme. */
export function amountLabel(set: { reps: number; seconds?: number | null }): string {
  return set.seconds == null ? `${set.reps}` : `${set.seconds} s`;
}

/** Propis jedne serije kako se prikazuje: „8–12“ ponavljanja, ili „30–60 s“ kad je vežba na vreme. */
export function prescriptionLabel(plan: {
  repRangeMin: number;
  repRangeMax: number;
  secondsMin?: number | null;
  secondsMax?: number | null;
}): string {
  return plan.secondsMin == null || plan.secondsMax == null
    ? repRangeLabel(plan.repRangeMin, plan.repRangeMax)
    : `${repRangeLabel(plan.secondsMin, plan.secondsMax)} s`;
}
