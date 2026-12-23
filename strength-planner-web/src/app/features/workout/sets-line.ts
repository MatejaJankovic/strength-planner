import { amountLabel } from '../../shared/amount-label';
import { loadLabel } from './load-label';

/** Polja serije koja red čita; imaju ih i upisana serija i serija „prošli put“. */
export interface SetLine {
  weightKg: number;
  reps: number;
  seconds?: number | null;
  bodyweightLoadKg: number;
}

/** Opterećenje ispred broja: „80 kg × “. Vežba na vreme bez tereta ga nema („45 s“, a ne „0 kg × 45 s“). */
function loadPrefix(set: SetLine): string {
  return set.seconds != null && set.weightKg === 0 && set.bodyweightLoadKg === 0
    ? ''
    : `${loadLabel(set.weightKg, set.bodyweightLoadKg > 0)} × `;
}

/** Jedna serija: „80 kg × 10“, „TM + 5 kg × 8“, „45 s“, „24 kg × 45 s“. */
export function setLabel(set: SetLine): string {
  return `${loadPrefix(set)}${amountLabel(set)}`;
}

/**
 * Serije vežbe u jednom redu, za skupljenu karticu i za „Prošli put“: „80 kg × 10, 9, 9“ kad su sve na istoj
 * težini, a „80 kg × 10, 82,5 kg × 8“ kad nisu. Isti oblik na oba mesta, da se dva reda porede okom.
 */
export function setsLine(sets: readonly SetLine[]): string {
  if (sets.length === 0) {
    return '';
  }

  const first = sets[0];
  const sameLoad = sets.every(
    (set) => set.weightKg === first.weightKg && (set.bodyweightLoadKg > 0) === (first.bodyweightLoadKg > 0),
  );

  return sameLoad ? `${loadPrefix(first)}${sets.map(amountLabel).join(', ')}` : sets.map(setLabel).join(', ');
}
