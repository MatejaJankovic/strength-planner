/**
 * Nazivi koji sa servera stižu na engleskom, onako kako ih ekran piše. Prevod je samo u prikazu: vrednosti opcija,
 * ključevi i ono što se šalje serveru ostaju kakvi jesu, jer po njima rade pravila i izvoz podataka. Nepoznata
 * vrednost se prikazuje kakva je stigla.
 */

/** Redosled je i redosled na ekranu: glave leđa i ramena stoje jedna do druge, a noge zajedno. */
const MUSCLES: readonly (readonly [string, string])[] = [
  ['Chest', 'Grudi'],
  ['Lats', 'Latovi'],
  ['Upper Back', 'Gornja leđa'],
  ['Front Delts', 'Prednji deltoid'],
  ['Side Delts', 'Bočni deltoid'],
  ['Rear Delts', 'Zadnji deltoid'],
  ['Biceps', 'Biceps'],
  ['Triceps', 'Triceps'],
  ['Quads', 'Kvadriceps'],
  ['Hamstrings', 'Zadnja loža'],
  ['Glutes', 'Gluteus'],
  ['Calves', 'Listovi'],
  ['Abs', 'Trbuh'],
];
const MUSCLE_LABELS = new Map(MUSCLES);
const MUSCLE_ORDER = new Map(MUSCLES.map(([name], index) => [name, index]));

const EQUIPMENT_LABELS = new Map([
  ['Barbell', 'Šipka'],
  ['Dumbbell', 'Bučice'],
  ['Machine', 'Mašina'],
  ['Cable', 'Sajla'],
  ['Bodyweight', 'Telesna masa'],
]);

export function muscleLabel(name: string): string {
  return MUSCLE_LABELS.get(name) ?? name;
}

/** Mišići redom kojim se prikazuju; nepoznati idu na kraj, onim redom kojim su stigli. */
export function inMuscleOrder<T>(items: readonly T[], muscleOf: (item: T) => string): T[] {
  const position = (item: T) => MUSCLE_ORDER.get(muscleOf(item)) ?? MUSCLES.length;
  return [...items].sort((first, second) => position(first) - position(second));
}

export function equipmentLabel(name: string): string {
  return EQUIPMENT_LABELS.get(name) ?? name;
}

/** „Day A“ iz ugrađenog šablona je „Dan A“. „Upper A“ i „Push“ ostaju: tako se ti treninzi zovu i u teretani. */
export function workoutDayName(name: string): string {
  return name.replace(/^Day (?=[A-Z]$)/, 'Dan ');
}
