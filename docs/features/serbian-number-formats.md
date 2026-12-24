# Brojevi i datumi na srpskom

Izveštaj o testiranju (G8 i odeljak „Jezik i formati“): isti broj se na dva ekrana pisao na dva načina. Tonaža je u
istoriji bila „7.628 kg“, a u statistici „7,628 kg“, što se kod nas čita kao sedam i po kilograma. Težine su negde imale
tačku, a negde zarez.

## Šta je promenjeno

- **Zarez za decimale, tačka za hiljade**, na svim ekranima: „77,5 kg“, „7.628 kg“, „Umor 0,42“.
- **Podignuta težina ima do dve decimale.** Spisak serija, propis i oznaka „Sledeće“ su zaokruživali na jednu, pa je
  upisanih 81,25 kg pisalo „81.3 kg“, a polje za unos pored toga „81,25“. Procena maksimuma i broj serija ostaju na
  jednoj decimali, jer tačnije od toga nisu.
- **Datumi imaju četiri oblika**, sa brojem meseca svuda: „16. 12. 2026.“, „16. 12.“, „sre, 16. 12.“ i „Novembar 2026.“ kao
  naslov meseca. Ranije ih je bilo sedam, na primer „16.12.2026.“ i „čet, 12. nov“.
- **Grafik e1RM-a** je brojeve pisao po jeziku pregledača, pa je na telefonu na engleskom imao tačku. Sada piše isto na
  svakom. Kad istorija vežbe pređe granicu godine, oznake na osi nose i godinu.
- **Oblik imenice uz broj serija**: „3 serije“, a ne „3 serija“. Kod decimalnog broja odlučuje poslednja decimala („2,3
  serije“, „2,5 serija“), po pravilima koja koristi i Unicode CLDR.
- Pad na trendu ima pravi znak minus („↓ −2,5 kg“), kao i rezime treninga.

## Kako je napravljeno

Sve ide kroz `shared/decimal.ts` (`decimalLabel`, `formatKg`), a u šablonima kroz oznake `kg` i `decimal`. Ranije su
postojale tri funkcije sa istim imenom `formatKg` i tri različita rezultata.

Angular-ov `number` i `Intl` se namerno ne koriste. Podrška za srpski sa latiničnim pismom nije ista na svakom telefonu, a
`number` bez registrovanog jezika piše engleski oblik; tako je greška i nastala.

**Polja za unos imaju svoj oblik.** Tekst iz polja za težinu se čita nazad, pa nema tačku za hiljade: „1.000“ bi se
pročitalo kao 1. Vrednosti u poljima tipa `number` i u listama za izbor ostaju sa tačkom, jer ih tako traži pregledač.
Unos i dalje prima i zarez i tačku.

Izvoz podataka se ne menja: to je JSON za druge programe.

## Provera

Zajednička pravila imaju testove u `shared/decimal.spec.ts`, `sets-label.spec.ts`, `day-label.spec.ts` i
`plural.spec.ts`, a ekrani statistike u `analytics-numbers.spec.ts`. Uživo na 390 px su pregledani statistika, istorija,
trening, plan, vežbe i maksimumi: tačka je ostala samo ispred hiljada, i nijedan ekran se ne preliva.
