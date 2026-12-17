# Polja za unos: ono što piše je ono što se čuva (G1, G4, G6)

Tri nalaza iz izveštaja o testiranju (16. 12. 2026). Sva tri su bila između polja na ekranu i modela iza
njega, gde ih postojeći testovi nisu videli.

## G1: prazno polje ponavljanja upisivalo je seriju od 1 ponavljanja

**Šta se dešavalo.** Na ekranu treninga obrišeš broj ponavljanja i tapneš „Dodaj seriju“. `Number('')` je
`0`, granica ga digne na 1, i upiše se serija od jednog ponavljanja. Ta serija ulazi u predlog sledeće
težine.

**Sada.** Prazno ili nečitljivo polje zadržava broj koji je imalo. Polje ga ponovo pokazuje.

## G4: polje je pokazivalo jedno, a računalo se drugo

**Test-serija (ekran za 1RM).** Prvi unos 20 ponavljanja se spusti na 12 (granica Epley-a). Drugi unos,
30, ostajao je ispisan, a računalo se sa 12. Angular prepisuje `[value]` samo kad se vezana vrednost
promeni, a model je već držao 12. Isti kvar je runda 8 našla u `MeasureInput` i `profile-home.ts`.

**Rešenje za sva takva polja.** Jedan pomoćnik, `shared/number-field.ts` (`commitNumber`):
- prazno polje dobija vrednost koju pozivalac zada: ponavljanja zadržavaju stari broj, a polje za 1RM i
  težina test-serije padaju na nulu, jer tu prazno znači „bez vrednosti“ (vidi G6);
- broj se svede u granice i **uvek** upiše nazad u polje;
- zarez se čita kao decimalna tačka.

Koriste ga polje ponavljanja na treningu, polje 1RM, oba polja test-serije i editor šablona.

**Editor šablona: ekran 12–8, sačuvano 3×8.** Reprodukovano uživo. Pravilo „opseg ostaje opseg“ je
pomeralo drugu granicu kad se polje potvrdi. Polje se potvrđuje tek kad ga dodir napusti, a to je
upravo tap na „Sačuvaj“. Ekran je zato pokazivao 12–8 u trenutku tapa, a šablon je dobio 8–8, bez
ikakve poruke. Upisivanje u susedno polje (predlog iz izveštaja) ne bi pomoglo, jer se sve dešava u
istom tapu.

Sada se druga granica **ne pomera**:
- obrnut opseg ostaje kako je otkucan;
- oba polja su označena, a ispod reda piše „„Od“ (12) je veće od „do“ (8).“;
- „Sačuvaj šablon“ je ugašen, uz razlog „Kod neke vežbe je „od“ veće od „do“. Ispravi opseg.“

Test koji je tražio staro pomeranje zamenjen je testom za novo pravilo.

## G6: „Nastavi na plan“ je brisao otkucan 1RM

**Šta se dešavalo.** Ukucaš maksimum, ne tapneš „Sačuvaj“, pa „Nastavi na plan“. Vrednost nestane bez
upozorenja, a blok krene bez nje.

**Prva verzija ispravke** je pri nastavku sve otkucano sačuvala sama, bez pitanja. Pregled je našao da
je to druga strana iste greške:
- prazno polje je tada značilo „zadrži broj“, pa je i obrisan pogrešan unos bio sačuvan;
- broj koji je granica svela (otkucano 600, ili „142,5“ koje polje za broj pročita kao 1425) sačuvao
  bi se kao 500 kg istim tapom kojim je potvrđen, pre nego što ga je vežbač video.

**Sada.** „Nastavi na plan“ ne prelazi preko otkucanog, ali ni ne čuva naslepo:
- ako ničeg otkucanog nema, ide pravo na plan;
- ako ima, odmah iznad dugmeta piše šta još nije sačuvano (npr. „Bench Press 500 kg“, ili otvorena
  test-serija „Back Squat: test-serija 100 kg × 5“) i nudi „Sačuvaj i nastavi“, „Nastavi bez čuvanja“ i
  „Ostani“;
- greška čuvanja se prikazuje u istom okviru, pored dugmadi, a ne na vrhu duge strane; posle greške se
  spisak maksimuma čita ponovo, jer je deo možda sačuvan;
- dok čuvanje traje, polja i dugmad redova su zaključani, a nastavak čeka i kad se neki red čuva sam
  (inače bi ishod tog čuvanja nestao sa ekranom);
- obrisano polje za 1RM briše otkucano (nula, kao i ranije), pa nema šta da se ponudi.

## Usput, iz pregleda

- `MeasureInput` (masa, visina i uzrast u registraciji) nije zaokruživao otkucano na korak: uzrast 30.4
  je prikazivao kao 30, a slao 30.4, i server je nalog odbijao tek na poslednjem pitanju. Sada svodi na
  korak pre granica.
- Komentar funkcije `isClash` je bio zalutao na novu `isInverted`.

## Provera

- Klijent 712 → 731 testova (novi: `number-field.spec.ts`, `one-rep-max-setup.spec.ts`, polje
  ponavljanja u `workout-session.spec.ts`, obrnut opseg u `custom-templates.spec.ts`, korak u
  `measure-input.spec.ts`). Testovi ekrana za 1RM idu kroz prava polja i dugmad, jer su vezivanja deo
  kvara. `npm run build` prolazi; `one-rep-max-setup.scss` je sa okvirom pitanja na 6,92 kB (upozorenje
  na 6, tvrda granica 8).
- **Novi testovi na starom kodu** (komponenta vraćena na `main`, testovi pušteni):

  | Stari kod | Pada |
  | --- | --- |
  | Ekran treninga (G1) | 2 |
  | Ekran za 1RM (G4 test-serija, G6) | 4 od 5 (peti proverava da se bez otkucanog ide pravo dalje, što je i ranije radilo) |
  | Editor šablona (G4) | 1 |

  Ovo je izmereno na prvoj verziji; okvir pitanja pri nastavku je došao posle pregleda.
- **Mutacije posle pregleda** (jedno pravilo vraćeno, testovi pušteni, kod vraćen):

  | Mutacija | Pada |
  | --- | --- |
  | Prazno 1RM polje zadržava broj | 1 |
  | Nastavak čuva bez pitanja | 6 |
  | Šablon ekrana ne predaje polje test-seriji | 1 |
  | Nastavak ne čeka čuvanje reda | 1 |
  | Otvorena test-serija se ne čuva | 1 |
  | `MeasureInput` bez svođenja na korak | 2 |

- **Uživo**, na širini telefona 375 px:
  - šablon: „od“ 12, „do“ 8, pa odmah tap na „Sačuvaj“ → dugme ugašeno, poruka ispod reda, ništa
    sačuvano (pre izmene: sačuvano 3×8); stranica bez prelivanja (375 px, poruka završava na 330);
  - test-serija: 20 → polje pokazuje 12; zatim 30 → polje pokazuje 12;
  - 1RM čučnja 142,5 kg otkucan bez „Sačuvaj“, tap na „Nastavi na plan“ → zapis 142,5 kg (Manual)
    sačuvan, ekran prešao na plan (prva verzija, koja je čuvala bez pitanja);
  - posle pregleda: bench 600 bez „Sačuvaj“, tap na „Nastavi na plan“ → okvir iznad dugmeta „Ovo još nije
    sačuvano: Bench Press 500 kg“ sa tri izbora, ništa poslato, bez prelivanja na 375 px;
  - trening: polje ponavljanja obrisano, tap na „Dodaj seriju“ → upisano „2,5 kg × 8“, polje opet
    pokazuje 8.

## Usput nađeno, za korak 4

Polje `type="number"` u Chrome-u na računaru **odbacuje zarez**: otkucano „142,5“ postaje „1425“, a
granica to svede na 500 kg. Pomoćnik zarez nikad ne vidi, jer ga pregledač ukloni pre njega. Ovo nije
uvela ova grana (tako je bilo i ranije), a sa njom se bar vidi: polje pokazuje 500. Rešenje je polje za
težinu kao tekstualno polje sa `inputmode="decimal"`, što je već korak 4 („kucanje težine“). Kako se
ponaša tastatura na srpskom telefonu, proverava se tamo.
