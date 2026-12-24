import { ExercisePlanDto } from '../../core/models/training.models';
import { isCalibrationEntry } from './calibration';

/** What is typed for the next set of one exercise, before it is logged. */
export interface SetDraft {
  weightKg: number;
  /** Ponavljanja, ili 0 kad je vežba na vreme. */
  reps: number;
  /** Trajanje u sekundama kad plan propisuje trajanje, inače null. */
  seconds: number | null;
  rir: number;
  isFailure: boolean;
}

export const REP_STEP_MIN = 1;
export const REP_STEP_MAX = 100;

/** Trajanje serije: granice su iste kao na serveru (`TrainingConstants.MaxHoldSeconds`), a dugmad idu po pet sekundi. */
export const HOLD_MIN = 1;
export const HOLD_MAX = 600;
export const HOLD_STEP = 5;

/**
 * Unos s kojim kartica počinje. Double progression: cilj je postepeno +1 ka vrhu opsega, pa je
 * default poslednja odrađena serija (ili donja granica opsega), a ne rep-max.
 */
export function initialDraft(plan: ExercisePlanDto): SetDraft {
  const lastLog = plan.setLogs[plan.setLogs.length - 1];
  if (plan.secondsMin != null) {
    // Serija na vreme nema rezervu ni otkaz: drži se zadato vreme.
    return {
      weightKg: lastLog?.weightKg ?? plan.targetWeightKg ?? 0,
      reps: 0,
      seconds: lastLog?.seconds ?? plan.secondsMin,
      rir: 0,
      isFailure: false,
    };
  }

  return {
    weightKg: lastLog?.weightKg ?? plan.targetWeightKg ?? 0,
    reps: lastLog?.reps ?? plan.repRangeMin,
    seconds: null,
    rir: lastLog?.rir ?? plan.targetRir,
    // Otkaz se ne prenosi na sledeću seriju: to je izuzetak, ne podrazumevano stanje.
    // Kalibraciona serija je jedini slučaj u kome je otkaz propisan.
    isFailure: isCalibrationEntry(plan),
  };
}

/** U unosu stoji serija koju server prima: bar jedno ponavljanje, ili bar jedna sekunda. */
export function isLoggable(draft: Pick<SetDraft, 'reps' | 'seconds'>): boolean {
  return draft.seconds == null ? draft.reps >= REP_STEP_MIN : draft.seconds >= HOLD_MIN;
}
