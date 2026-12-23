/**
 * „4.380 kg": tonaža na ceo kilogram, sa tačkom za hiljade. Tačka se umeće ručno, a ne kroz `Intl`, jer podrška
 * za srpski sa latiničnim pismom nije ista na svakom telefonu, a „4,380 kg" se kod nas čita kao četiri i po.
 */
export function tonnageLabel(kg: number): string {
  return `${Math.round(kg)
    .toString()
    .replace(/\B(?=(\d{3})+(?!\d))/g, '.')} kg`;
}
