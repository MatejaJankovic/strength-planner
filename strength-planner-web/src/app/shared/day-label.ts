const WEEKDAYS = ['ned', 'pon', 'uto', 'sre', 'čet', 'pet', 'sub'];

/** „16. 12.“, a sa godinom „16. 12. 2026.“. */
export function shortDate(day: Date, withYear = false): string {
  const label = `${day.getDate()}. ${day.getMonth() + 1}.`;
  return withYear ? `${label} ${day.getFullYear()}.` : label;
}

/** „sre, 16. 12.“: dan u listi. Godina se ne piše, jer blok traje nekoliko nedelja. */
export function dayLabel(day: Date): string {
  return `${WEEKDAYS[day.getDay()]}, ${shortDate(day)}`;
}

/**
 * Dan iz datuma koji nema sat (server šalje ponoć po UTC-u). Čita se kao dan u kalendaru: kao trenutak bi zapadno
 * od Griniča pao na prethodni dan.
 */
export function calendarDay(iso: string): Date {
  const [year, month, day] = iso.slice(0, 10).split('-').map(Number);
  return new Date(year, month - 1, day);
}

/** „16. 12. 2026.“ iz datuma koji nema sat: početak plana. */
export function calendarDateLabel(iso: string): string {
  return shortDate(calendarDay(iso), true);
}
