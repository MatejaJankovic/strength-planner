# Kartica vežbe kao zasebna komponenta

Prvi korak četvrtog dela plana (ekran treninga). Ekran treninga je imao 1.064 linije koda, 557 linija
šablona i stil od 6,86 kB, iznad upozorenja od 6 kB i blizu tvrde granice od 8 kB. Sledeće izmene (kucanje
težine, prošli rezultat, cilj po seriji, sažete kartice) sve idu u karticu vežbe, pa je kartica prvo
izdvojena, bez promene ponašanja.

## Šta je gde

- **`exercise-card.ts/html/scss`** je jedna vežba: propis i napomene, unos sledeće serije, upisane serije,
  zamena i uklanjanje.
- **`set-draft.ts`** sadrži unos serije (`SetDraft`) i početni unos (`initialDraft`), koje koriste i ekran
  i kartica.
- **Ekran treninga** zadržava sve što zna za ceo trening: red serija na telefonu, dupli dodir, pauzu,
  ispravku završenog treninga, brisanje serije i unose svih kartica.

Kartica ne piše serije na server. Javlja šta je lifter uradio (`draftChange`, `submitted`,
`editRequested`, `deleteRequested`), a ekran odlučuje. Isto je i sa zamenom: kartica učitava ponudu i javlja
izbor (`swapConfirmed`), a zamenu šalje ekran. Izbor zamene je otvoren na najviše jednoj kartici
(`swapOpen`), a dok jedna zamena čeka server, nijedna kartica ne šalje drugu (`swapping`). Samo uklanjanje
kartica šalje sama, kao što to već radi `app-add-exercise`.

| Fajl | Pre | Posle |
| --- | --- | --- |
| `workout-session.ts` | 1.064 linije | 846 |
| `workout-session.html` | 557 | 230 |
| `workout-session.scss` | 520 linija, 6,86 kB (upozorenje) | 204, ispod 6 kB |
| `exercise-card.*` | — | 270 + 347 + 367 linija, stil ispod 6 kB |

Stilovi su preneti bez izmene. Komponenta ne vidi stil druge komponente, pa `cta` i `card__hint` postoje
u oba stila, jer ih koriste i ekran i kartica. `iconbtn` je preseljen u karticu, jer ga ekran ne koristi.

## Kako je provereno da se ništa nije promenilo

- **Izgled:** na 375 px, za trening u toku (sa otvorenim izborom zamene) i za završen trening, zapisan je
  svaki element kartica. Za svaki je uzet položaj, veličina i 21 izračunato svojstvo stila, na ovoj grani i
  na `main`. Rezultat: 64 od 64 i 36 od 36 elemenata isti. Jedina razlika je `min-height` same kartice:
  `auto` na `main`, gde je kartica stavka mreže, i `0px` ovde, gde je stavka mreže njen omotač. Položaj i
  veličina su isti.
- **Ponašanje uživo:** dodavanje serije (5 kg × 8, RIR 2) je pokrenulo pauzu. Izmena je obeležila red i
  dugme „Sačuvaj izmenu“, i serija je postala 5 × 7. Posle brisanja se vratilo „Zameni vežbu“.
- **Testovi:** postojeći testovi ekrana treninga crtaju karticu, ali serije upisuju pozivom metoda ekrana.
  Dva testa su zvala metode koje su prešle u karticu. Test zamene sada ide kroz dugmad kartice, a test
  unosa zove ono što kartica javlja (`patchDraft`).
- **Novi testovi zamene.** Logika zamene je ovim premeštanjem promenila oblik. Ranije je kartica poredila
  `swapPlanId`, sada čita svoj ulaz `swapOpen`. Pravilo iz pregleda #111 (kasni odgovor za karticu čiji je
  izbor zatvoren se odbacuje) nije imalo test, pa su dodata tri: kasna ponuda, kasna greška i neuspelo
  učitavanje.
  - Merenje je pokazalo nešto neočekivano. Bez provere na ponudi test i dalje prolazi, jer se zatvoren
    izbor ne crta, a ponovno otvaranje briše staru ponudu. Za ponudu je ta provera sada samo urednost, i
    komentar to kaže.
  - Bez provere na grešci pada 1 test. Kasna greška bi iznad kartica javila da ponuda nije učitana, dok je
    otvoren izbor druge kartice.

## Šta je pregled našao

- **Jedna promena ponašanja, suprotno tvrdnji „bez promene“.** `swapping` je na `main` bio jedan za ceo
  ekran. U prvoj verziji ove grane imala ga je svaka kartica, pa je, dok zamena na jednoj kartici čeka
  server, druga kartica mogla da pošalje svoju. Na `main` je tada njeno dugme bilo ugašeno i pisalo
  „Menjam…“. Zamenu sada opet šalje ekran, sa jednim `swapping`, a test proverava baš taj slučaj (bez
  prosleđivanja `swapping` kartici pada 1 test).
- **Veza kartice sa ekranom za serije nije imala test.** Svaki test je zvao metode ekrana, pa je mogla da
  se obriše bilo koja veza (`submitted`, `editRequested`, `deleteRequested`…) i sve bi ostalo zeleno. Novi
  test upisuje, menja i briše seriju kroz dugmad kartice. Bez veze `submitted` pada 1, bez
  `deleteRequested` pada 1.
- Ova beleška je tvrdila da je `iconbtn` kopiran; preseljen je, a kopiran je `card__hint`.

## Brojevi

- Server 2326 (bez izmena), klijent 767 → 772, `npm run build` prolazi. Upozorenje za stil ekrana treninga
  je nestalo; ostala su dva stara (`plan-home`, `one-rep-max-setup`).
