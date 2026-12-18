/** The server's limit on a name (`CreateExerciseRequest.Name`, `[MaxLength(128)]`). */
export const EXERCISE_NAME_MAX_LENGTH = 128;

/**
 * Why a new exercise cannot have the name `value`, or null when it can.
 *
 * Report G9: a name of only spaces passed the old `Validators.required`, was trimmed to nothing and came
 * back as "The Name field is required."; a name over the limit was told "Unesi naziv vežbe."; a taken
 * one "Radnja nije moguća u trenutnom stanju". Each now has its own message, before anything is sent.
 *
 * A name is taken when an exercise the lifter can see carries it, ignoring case, which is the server's
 * rule: built-in exercises and the lifter's own, and those are exactly what the catalogue lists.
 */
export function exerciseNameProblem(value: string, existingNames: readonly string[]): string | null {
  const name = value.trim();

  if (name.length === 0) {
    return 'Unesi naziv vežbe.';
  }

  if (name.length > EXERCISE_NAME_MAX_LENGTH) {
    return `Naziv može da ima najviše ${EXERCISE_NAME_MAX_LENGTH} znakova, a ovaj ima ${name.length}.`;
  }

  const lower = name.toLowerCase();
  const taken = existingNames.find((existing) => existing.toLowerCase() === lower);
  return taken === undefined ? null : `Vežba „${taken}“ već postoji u katalogu.`;
}

/**
 * What to say when the server refuses the name as taken (409) and the reloaded list does not show which
 * exercise holds it (the reload failed, or the database compares case differently from the browser).
 * The only conflict this endpoint returns is a taken name, and the production server sends no detail,
 * so the reason is read from the status (round 20).
 */
export const NAME_TAKEN_ON_SERVER = 'Vežba sa tim nazivom već postoji. Izaberi drugi naziv.';
