import { OneRepMaxDto } from '../core/models/analytics.models';
import { MesocycleDto } from '../core/models/training.models';
import { TIMED } from './amount-label';

export interface ExerciseWithoutMax {
  exerciseId: string;
  name: string;
}

/**
 * Vežbe iz bloka za koje ne postoji nijedan zapis maksimuma, po abecedi. Čitaju ga napomena na ekranu Trening i ekran
 * na koji ona vodi, da obećano i prikazano budu isti spisak.
 *
 * Pita se **spisak maksimuma**, a ne upisan cilj u planu. Cilj je prazan i kad maksimum postoji ali ga blok još nije
 * pokupio (npr. unet je posle generisanja), pa bi po njemu ovde stajale i vežbe koje odgovor imaju. Prva verzija ovog
 * spiska je baš tako izlistala osamnaest vežbi, među njima i dve sa upisanim maksimumom.
 *
 * Vežbe koje diže sopstvena masa se ne broje: njima je nula dodatih tačan prvi propis, a ne nepoznanica. Ni vežbe na
 * vreme: one maksimum nemaju.
 */
export function exercisesWithoutMax(plan: MesocycleDto, maxes: OneRepMaxDto[]): ExerciseWithoutMax[] {
  const known = new Set(maxes.map((item) => item.exerciseId));
  const names = new Map<string, string>();

  for (const item of plan.weeks.flatMap((week) => week.sessions).flatMap((session) => session.exercisePlans)) {
    if (!item.isBodyweight && item.exerciseType !== TIMED && !known.has(item.exerciseId)) {
      names.set(item.exerciseId, item.exerciseName);
    }
  }

  return [...names]
    .map(([exerciseId, name]) => ({ exerciseId, name }))
    .sort((a, b) => a.name.localeCompare(b.name));
}
