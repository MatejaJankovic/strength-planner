import { ExercisePlanDto } from '../../core/models/training.models';
import { isCalibrationEntry } from './calibration';

/** What is typed for the next set of one exercise, before it is logged. */
export interface SetDraft {
  weightKg: number;
  reps: number;
  rir: number;
  isFailure: boolean;
}

export const REP_STEP_MIN = 1;
export const REP_STEP_MAX = 100;

/**
 * Unos s kojim kartica počinje. Double progression: cilj je postepeno +1 ka vrhu opsega, pa je
 * default poslednja odrađena serija (ili donja granica opsega), a ne rep-max.
 */
export function initialDraft(plan: ExercisePlanDto): SetDraft {
  const lastLog = plan.setLogs[plan.setLogs.length - 1];
  return {
    weightKg: lastLog?.weightKg ?? plan.targetWeightKg ?? 0,
    reps: lastLog?.reps ?? plan.repRangeMin,
    rir: lastLog?.rir ?? plan.targetRir,
    // Otkaz se ne prenosi na sledeću seriju: to je izuzetak, ne podrazumevano stanje.
    // Kalibraciona serija je jedini slučaj u kome je otkaz propisan.
    isFailure: isCalibrationEntry(plan),
  };
}
