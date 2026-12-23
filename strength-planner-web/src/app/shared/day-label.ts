const WEEKDAYS = ['ned', 'pon', 'uto', 'sre', 'čet', 'pet', 'sub'];

/** „sre, 16. 12.“: dan u listi. Godina se ne piše, jer blok traje nekoliko nedelja. */
export function dayLabel(day: Date): string {
  return `${WEEKDAYS[day.getDay()]}, ${day.getDate()}. ${day.getMonth() + 1}.`;
}

/**
 * Dan iz datuma koji nema sat (server šalje ponoć po UTC-u). Čita se kao dan u kalendaru: kao trenutak bi zapadno
 * od Griniča pao na prethodni dan.
 */
export function calendarDay(iso: string): Date {
  const [year, month, day] = iso.slice(0, 10).split('-').map(Number);
  return new Date(year, month - 1, day);
}
