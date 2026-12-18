import { ExercisePlanDto } from '../../core/models/training.models';

/**
 * Vežba čija je kartica otvorena kad lifter nije sam izabrao drugu (izveštaj o testiranju: trening sa
 * šest vežbi bio je preko šest ekrana na telefonu, a radi se jedna vežba u isto vreme).
 *
 * Tekuća je vežba sa najdaljom upisanom serijom ako joj fale serije; ako ne fale, prva sledeća kojoj
 * fale, pa tek onda prva pre nje. Ne prva u nizu kojoj fale: ko svesno stane na tri serije od četiri i
 * pređe na sledeću vežbu, ne treba da mu se stara vraća čim završi novu. Kad nijednoj ne fali ništa,
 * nijedna nije otvorena.
 *
 * Samo dok se trening sprema ili traje. Odrađen ili preskočen trening je istorija: sve kartice su
 * skupljene u red sa serijama, a otvara se ona koju lifter dodirne (na primer da ispravi seriju).
 */
export function currentExercisePlanId(status: string, plans: readonly ExercisePlanDto[]): string | null {
  if (status !== 'Planned' && status !== 'InProgress') {
    return null;
  }

  const missesSets = (plan: ExercisePlanDto) => plan.setLogs.length < plan.targetSets;

  let furthest = -1;
  plans.forEach((plan, index) => {
    if (plan.setLogs.length > 0) {
      furthest = index;
    }
  });

  if (furthest >= 0 && missesSets(plans[furthest])) {
    return plans[furthest].id;
  }

  const after = plans.slice(furthest + 1).find(missesSets);
  return (after ?? plans.slice(0, Math.max(furthest, 0)).find(missesSets))?.id ?? null;
}
