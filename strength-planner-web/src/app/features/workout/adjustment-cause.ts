import { SetAdjustmentDto } from '../../core/models/training.models';
import { muscleLabel } from '../../shared/domain-labels';

/**
 * Oznaka pored pomerenog predloga serija u rezimeu posle treninga: koji mišić je tražio
 * izmenu, i da li ju je tražila nedelja ili jedan pretrpan trening.
 *
 * Razlika nije ukras. Kada granica serija po treningu spusti vežbu, nedelja tog mišića je
 * često **ispod** cilja - oznaka koja kaže samo „Grudi“ pored strelice nadole tada zvuči kao
 * da je grudi bilo previše za nedelju, a bilo ih je previše za jedan trening.
 */
export function adjustmentCause(change: Pick<SetAdjustmentDto, 'muscle' | 'reason'>): string | null {
  if (!change.muscle) {
    return null;
  }

  const muscle = muscleLabel(change.muscle);
  return change.reason === 'SessionCeiling' ? `${muscle} · pun trening` : muscle;
}
