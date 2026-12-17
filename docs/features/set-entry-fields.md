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
- prazno polje zadržava staru vrednost;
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

**Sada.** „Nastavi na plan“ prvo sačuva svaki otkucan, a nesačuvan maksimum, i tek onda ide dalje.
Dugme dotle čeka. Ako čuvanje ne uspe, ekran ostaje, otkucano ostaje u polju, a poruka kaže zašto.

## Provera

- Klijent 712 → 724 testova (novi: `number-field.spec.ts`, `one-rep-max-setup.spec.ts`, polje
  ponavljanja u `workout-session.spec.ts`, obrnut opseg u `custom-templates.spec.ts`); `npm run build`
  prolazi, uz ista tri upozorenja o veličini stilova kao na `main`.
- **Novi testovi na starom kodu** (komponenta vraćena na `main`, testovi pušteni):

  | Stari kod | Pada |
  | --- | --- |
  | Ekran treninga (G1) | 2 |
  | Ekran za 1RM (G4 test-serija, G6) | 4 od 5 (peti proverava da se bez otkucanog ide pravo dalje, što je i ranije radilo) |
  | Editor šablona (G4) | 1 |

- **Uživo**, na širini telefona 375 px:
  - šablon: „od“ 12, „do“ 8, pa odmah tap na „Sačuvaj“ → dugme ugašeno, poruka ispod reda, ništa
    sačuvano (pre izmene: sačuvano 3×8); stranica bez prelivanja (375 px, poruka završava na 330);
  - test-serija: 20 → polje pokazuje 12; zatim 30 → polje pokazuje 12;
  - 1RM čučnja 142,5 kg otkucan bez „Sačuvaj“, tap na „Nastavi na plan“ → zapis 142,5 kg (Manual)
    sačuvan, ekran prešao na plan;
  - trening: polje ponavljanja obrisano, tap na „Dodaj seriju“ → upisano „2,5 kg × 8“, polje opet
    pokazuje 8.

## Usput nađeno, za korak 4

Polje `type="number"` u Chrome-u na računaru **odbacuje zarez**: otkucano „142,5“ postaje „1425“, a
granica to svede na 500 kg. Pomoćnik zarez nikad ne vidi, jer ga pregledač ukloni pre njega. Ovo nije
uvela ova grana (tako je bilo i ranije), a sa njom se bar vidi: polje pokazuje 500. Rešenje je polje za
težinu kao tekstualno polje sa `inputmode="decimal"`, što je već korak 4 („kucanje težine“). Kako se
ponaša tastatura na srpskom telefonu, proverava se tamo.
