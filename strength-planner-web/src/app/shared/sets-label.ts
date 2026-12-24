import { decimalLabel } from './decimal';
import { plural } from './plural';

/** „3 serije“, „12,5 serija“. Oblik prati broj koji se vidi, pa se prvo zaokružuje. */
export function setsLabel(count: number): string {
  const shown = Math.round(count * 10) / 10;
  return `${decimalLabel(shown)} ${plural(shown, 'serija', 'serije', 'serija')}`;
}
