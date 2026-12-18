import { ExercisePlanDto } from '../../core/models/training.models';

/**
 * Vežbe u kojima nije upisana nijedna serija, kad su u drugim vežbama upisane. Izveštaj o testiranju:
 * „Završi trening“ je zatvarao trening bez reči i kad cele vežbe nisu odrađene, a završen trening se
 * vraća samo ispravkom. Trening bez ijedne serije ovde ne spada: za njega ekran već kaže da će biti
 * zabeležen kao preskočen.
 */
export function untouchedExercises(plans: readonly Pick<ExercisePlanDto, 'exerciseName' | 'setLogs'>[]): string[] {
  if (!plans.some((plan) => plan.setLogs.length > 0)) {
    return [];
  }

  return plans.filter((plan) => plan.setLogs.length === 0).map((plan) => plan.exerciseName);
}

/** Nabrajanje kako se kaže: „A“, „A i B“, „A, B i C“. */
export function joinNames(names: readonly string[]): string {
  if (names.length <= 1) {
    return names.join('');
  }

  return `${names.slice(0, -1).join(', ')} i ${names[names.length - 1]}`;
}
