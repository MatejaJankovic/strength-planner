import { loadLabel } from './load-label';

/** Polja serije koja red čita; imaju ih i upisana serija i serija „prošli put“. */
export interface SetLine {
  weightKg: number;
  reps: number;
  bodyweightLoadKg: number;
}

/**
 * Serije vežbe u jednom redu, za skupljenu karticu: „80 kg × 10, 9, 9“ kad su sve na istoj težini, a
 * „80 kg × 10, 82,5 kg × 8“ kad nisu. Isti oblik kao „Prošli put“, da se dva reda porede okom.
 */
export function setsLine(sets: readonly SetLine[]): string {
  if (sets.length === 0) {
    return '';
  }

  const first = sets[0];
  const sameLoad = sets.every(
    (set) => set.weightKg === first.weightKg && (set.bodyweightLoadKg > 0) === (first.bodyweightLoadKg > 0),
  );
  if (sameLoad) {
    return `${loadLabel(first.weightKg, first.bodyweightLoadKg > 0)} × ${sets.map((set) => set.reps).join(', ')}`;
  }

  return sets.map((set) => `${loadLabel(set.weightKg, set.bodyweightLoadKg > 0)} × ${set.reps}`).join(', ');
}
