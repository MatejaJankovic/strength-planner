/** „106,3", „100": najviše jedna decimala, sa zarezom. Ručno, iz istog razloga kao `tonnageLabel`. */
export function decimalLabel(value: number): string {
  const rounded = Math.round(value * 10) / 10;
  return (Number.isInteger(rounded) ? `${rounded}` : rounded.toFixed(1)).replace('.', ',');
}
