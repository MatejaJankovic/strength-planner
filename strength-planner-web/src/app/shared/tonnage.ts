import { numberLabel } from './decimal';

/** „4.380 kg": tonaža na ceo kilogram, sa tačkom za hiljade. */
export function tonnageLabel(kg: number): string {
  return `${numberLabel(kg, 0)} kg`;
}
