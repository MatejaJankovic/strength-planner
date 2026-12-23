import { CompletedExerciseSummaryDto, CompleteSessionResultDto, WorkoutTotalsDto } from '../../core/models/training.models';
import { plural } from '../../shared/plural';

/** Trajanje kako se izgovara: „52 min“, „1 h 5 min“, „2 h“. */
export function durationLabel(minutes: number): string {
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  if (hours === 0) {
    return `${rest} min`;
  }

  return rest === 0 ? `${hours} h` : `${hours} h ${rest} min`;
}

/** Tonaža na ceo kilogram, sa tačkom za hiljade: „5.420 kg“ (format koji je vlasnik izabrao, #G8). */
export function tonnageLabel(kg: number): string {
  return `${Math.round(kg).toLocaleString('sr-Latn-RS')} kg`;
}

/** Serije i tonaža u jednom izrazu. Trening bez spoljnog opterećenja nema tonažu, pa se nula ne piše. */
export function totalsLabel(totals: WorkoutTotalsDto): string {
  const sets = `${totals.setCount} ${plural(totals.setCount, 'serija', 'serije', 'serija')}`;
  return totals.tonnageKg > 0 ? `${sets}, ${tonnageLabel(totals.tonnageKg)}` : sets;
}

/** Razlika tonaže prema prošlom treningu istog dana, ili null kad je na ceo kilogram nema. */
export function tonnageChange(current: WorkoutTotalsDto, previous: WorkoutTotalsDto): string | null {
  const change = Math.round(current.tonnageKg) - Math.round(previous.tonnageKg);
  if (change === 0) {
    return null;
  }

  return `${change > 0 ? '+' : '−'}${tonnageLabel(Math.abs(change))}`;
}

/**
 * Nedelja koju rezime najavljuje kao deload. Deload koji je baš ovaj trening pokrenuo ima svoju poruku, sa
 * ocenom umora, pa se ista nedelja ne najavljuje dvaput.
 */
export function announcedDeloadWeek(result: CompleteSessionResultDto): number | null {
  const week = result.nextDeloadWeek ?? null;
  return week !== null && week !== result.autoDeload?.deloadWeek ? week : null;
}

/**
 * Zašto uz rekord stoji strelica nadole (izveštaj o testiranju: PR i „75 kg ↓ −2.5“ na istoj vežbi). Rekord je
 * jedna serija, a predlog je ceo trening i ono što traži sledeća nedelja. Pred deload razlog je već rečen iznad
 * spiska.
 */
export function recordDropReason(
  summary: Pick<CompletedExerciseSummaryDto, 'isPr' | 'loadDropCause'>,
): string | null {
  if (!summary.isPr) {
    return null;
  }

  switch (summary.loadDropCause) {
    case 'HarderThanPlanned':
      return 'Rekord je iz najbolje serije. Težina ide naniže jer je trening u celini bio teži od plana: ostalo je manje rezerve ili ponavljanja nego što je propisano.';
    case 'LighterPrescription':
      return 'Rekord je iz najbolje serije. Težina ide naniže jer sledeća nedelja traži više ponavljanja ili veću rezervu.';
    case 'RecentEstimates':
      return 'Rekord je iz najbolje serije. Težina ide naniže jer predlog polazi od više skorašnjih procena, a ova je iznad njih.';
    default:
      return null;
  }
}
