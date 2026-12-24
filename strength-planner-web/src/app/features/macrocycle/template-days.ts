import { Goal, WorkoutTemplateDto } from '../../core/models/training.models';

/**
 * Dani šablona onako kako će ih blok dobiti. Vežbe su iste za svaki cilj, ali blok snage glavna
 * dizanja stavlja na početak treninga (Legs Specialization: leg press pre bugarskog čučnja).
 *
 * Prazan spisak se vraća kao null da se ne bi prikazao prazan okvir (rezervni šablon nema
 * dane).
 */
export function templateDaysFor(
  template: Pick<WorkoutTemplateDto, 'days' | 'strengthDays'> | undefined,
  goal: Goal,
): WorkoutTemplateDto['days'] | null {
  const days = goal === Goal.Strength && template?.strengthDays?.length ? template.strengthDays : template?.days;

  return days && days.length > 0 ? days : null;
}
