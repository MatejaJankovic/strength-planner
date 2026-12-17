/**
 * The number a field holds once the lifter commits it (a `change` event), written back into the field.
 *
 * Two defects share this one place:
 *
 * - **An emptied field is not a zero.** `Number('')` is `0`, so clearing the reps and tapping "Dodaj
 *   seriju" stored a set of one rep (report G1), and that set went into the next load proposal. An
 *   empty or unreadable field keeps `current`.
 * - **A field must show what is kept.** Angular rewrites `[value]` only when the bound value changes.
 *   When a bound clamps a typed number back to the value the model already holds (20 and then 30 on a
 *   12-rep cap), the model does not change, so the field kept showing 30 while 12 was used (report G4;
 *   round 8 found the same in `MeasureInput` and `profile-home.ts`). The value is therefore always
 *   written back by hand.
 *
 * A comma is read as a decimal point, since a Serbian keyboard types one.
 */
export function commitNumber(
  raw: string,
  current: number,
  normalize: (typed: number) => number,
  field?: HTMLInputElement | null,
  display: (value: number) => string = String,
): number {
  const trimmed = raw.trim();
  const typed = trimmed === '' ? Number.NaN : Number(trimmed.replace(',', '.'));
  const value = Number.isFinite(typed) ? normalize(typed) : current;

  if (field) {
    field.value = display(value);
  }

  return value;
}
