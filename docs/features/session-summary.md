# Rezime posle treninga

Izveštaj o testiranju, pet stavki: nema trajanja, tonaže ni poređenja; neodrađene vežbe su prazni redovi; pred
deload sve strelice idu nadole bez razloga; PR i „75 kg ↓ −2.5“ stoje zajedno bez objašnjenja; završen trening
pokazuje ugašenu dugmad za težinu i savet „unesi težinu po osećaju“.

## Šta je sada

- **Zbir** na vrhu: „16 serija, 5.420 kg · 1 h 5 min od prve do poslednje serije“ (`WorkoutTotals`).
- **„Prošli put (nedelja 2): 15 serija, 5.100 kg. Tonaža danas: +320 kg.“** Poredi se sa poslednjim odrađenim
  treningom istog dana u ranijoj nedelji istog bloka (`WorkoutComparison`). Deload je izuzet sa obe strane.
- Vežba bez serija ima oznaku **„nije odrađeno“**.
- **„Nedelja 4 je deload.“** kad je sledeći trening ovog dana u deload-u. Deload koji je pokrenuo baš ovaj
  trening već ima svoju poruku, pa se ne najavljuje dvaput.
- **Rekord uz strelicu nadole** nosi jednu rečenicu sa razlogom (`LoadDrop`): teži trening od plana, sledeća
  nedelja traži više ponavljanja ili rezerve, ili predlog polazi od više skorašnjih procena.
- **Kartica završenog treninga** nema polje za težinu, savete za unos ni cilj po seriji. „Ispravi trening“ ih
  vraća. Vežba bez serija piše „Vežba nije odrađena.“
- Isto važi za rezime posle ispravke: zbir se čita iz ispravljenih serija.

## Odluke

- **Trajanje je od prve do poslednje serije, i tako piše.** Početak treninga se ne čuva. Nova kolona bi važila
  samo za buduće treninge, a „Započni“ se često pritisne pre presvlačenja. Bez trajanja su: jedna serija, sve
  serije u istom minutu, i raspon preko pet sati (`MaxWorkoutMinutes`), što je trening ostavljen otvoren.
- **Preskočen trening zadržava karticu kakvu je imao**, jer može da se vrati na plan.
- Množina („1 serija, 2 serije, 5 serija“) je izdvojena iz ekrana plana u `shared/plural.ts`.
- Tonaža je u formatu 7.628 kg. Ostali brojevi u rezimeu čekaju zajednički format (korak 6).

## Šta je merenje uživo promenilo

Prvo pravilo je za rekord uz pad uvek krivilo težak trening ako je progresija tražila manje. Na test nalogu je
posle 60 kg do otkaza predlog bio 2,5 kg, a rečenica je krivila trening. Težak trening spušta težinu najviše 10%;
predlog su držale ranije procene od oko 3 kg. Trening je sada razlog samo kad predlog nije niži od onoga što je
progresija tražila.

## Testovi

Server: `WorkoutTotalsTests` (8), `LoadDropTests` (12), `SessionSummaryTests` (5, kroz pravi `CompleteAsync`), i
provera zbira u testu ispravke. Klijent: `completion-summary.spec.ts` (10), `plural.spec.ts` (1),
`exercise-card.spec.ts` (3 nova).

Svako pravilo je vraćeno i obara svoj test: isti dan, deload sa obe strane, najava deload-a, razlog pada, broj
serija po vežbi, granica trajanja, prednost deload-a u razlogu; na klijentu „nije odrađeno“, najava bez duplikata,
razlog samo uz rekord, kartica bez polja na završenom treningu i njeno vraćanje u ispravci.

Uživo, 390 px, bez prelivanja: „3 serije, 900 kg · 1 h 5 min od prve do poslednje serije“, „Prošli put (nedelja 2):
1 serija, 20 kg. Tonaža danas: +880 kg.“
