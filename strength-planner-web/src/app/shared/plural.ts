/**
 * Srpski ima tri oblika množine: 1 blok, 2–4 bloka, 5+ blokova. Brojevi 11–14 idu
 * u poslednji oblik bez obzira na poslednju cifru.
 *
 * Kod decimalnog broja oblik određuje poslednja decimala („2,3 serije“, „2,5 serija“), po pravilima koja koristi i
 * Unicode CLDR. Gleda se jedna decimala, koliko se uz imenicu i piše.
 */
export function plural(count: number, one: string, few: string, many: string): string {
  const lastTwo = Number.isInteger(count) ? Math.abs(count) % 100 : Math.round(Math.abs(count) * 10) % 10;
  const last = lastTwo % 10;

  if (lastTwo >= 11 && lastTwo <= 14) {
    return many;
  }

  if (last === 1) {
    return one;
  }

  return last >= 2 && last <= 4 ? few : many;
}
