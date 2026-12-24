/**
 * Broj kako se kod nas piše: zarez za decimale, tačka za hiljade („77,5“, „7.628“), bez nula na kraju. Ručno, a ne kroz
 * `Intl` ili Angular-ov `number`: podrška za srpski sa latiničnim pismom nije ista na svakom telefonu, a `number` bez
 * registrovanog jezika piše „7,628 kg“, što se kod nas čita kao sedam i po kilograma.
 *
 * Samo za prikaz. Polje za unos drži svoj oblik, jer se njegov tekst čita nazad i tačka za hiljade bi bila decimalna.
 */
export function numberLabel(value: number, maxDecimals: number): string {
  const factor = 10 ** maxDecimals;
  const rounded = Math.round(value * factor) / factor;
  const [whole, fraction] = String(rounded).split('.');
  const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return fraction ? `${grouped},${fraction}` : grouped;
}

/** „106,3“, „100“: najviše jedna decimala, za procene, serije i procente. */
export function decimalLabel(value: number): string {
  return numberLabel(value, 1);
}

/** „77,5“, „81,25“: podignuta težina i korak, sa dve decimale koliko i baza čuva. */
export function formatKg(value: number): string {
  return numberLabel(value, 2);
}
