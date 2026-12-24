# Objašnjenja na dodir

Izveštaj o testiranju: ko prvi put otvori trening nailazi na RIR, e1RM, TM i deload, a šta znače piše samo u uputstvu.

Pored oznake sada stoji ikonica ⓘ. Dodir otvara jednu ili dve rečenice na istom mestu, drugi dodir ih zatvara.

| Oznaka | Gde |
|---|---|
| RIR | uz izbor rezerve na kartici vežbe i uz test-seriju na strani maksimuma |
| e1RM | u rezimeu treninga i ispod grafika u statistici |
| TM | na kartici vežbe u završenom treningu i u rezimeu, kad ima vežbe sa sopstvenom masom |
| Deload | u zaglavlju treninga i na početku deload nedelje na ekranu „Trening“ |
| Ocena umora | u završenoj nedelji, kad se otvori |

## Odluke

- **Zatvoreno je dok se ne dodirne.** Kartica vežbe je skraćena u #184 baš zato što je na njoj bilo previše teksta, pa
  objašnjenje ne sme da ga vrati. Red sa oznakom je viši za oko 10 px, a meta za dodir je 44 px.
- **Običan `details` element**, a ne oblačić: radi na dodir, sa tastature i sa čitačem ekrana bez dodatnog koda, i ne
  prekriva dugmad pored.
- **Svi tekstovi su na jednom mestu** (`shared/components/term/term.ts`), da ista oznaka svuda znači isto. Rečenica o TM
  je tamo premeštena sa kartice vežbe.
- **Ocena umora** je imala objašnjenje samo u `title` atributu, koji telefon ne pokazuje. Sada je i ona ovde. Tekst kaže
  za koji nivo povlači lakšu nedelju, jer početniku ocena stoji, a deload zbog nje ne dobija.

## Usput, iz pregleda prethodne grane

- Prazna potvrda nove lozinke sada kaže šta fali; ranije dugme u tom slučaju nije uradilo ništa vidljivo.
- `scripts/check-theme-contrast.py` prepoznaje providnost i u listi selektora, posle ugnježdenog bloka, uz
  `:not(:disabled)` i u procentima. Prva verzija je sve to propuštala.
