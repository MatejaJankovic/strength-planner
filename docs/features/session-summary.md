# Rezime posle treninga

Izveštaj o testiranju, pet stavki: nema trajanja, tonaže ni poređenja; neodrađene vežbe su prazni redovi; pred
deload sve strelice idu nadole bez razloga; PR i „75 kg ↓ −2.5“ stoje zajedno bez objašnjenja; završen trening
pokazuje ugašenu dugmad za težinu i savet „unesi težinu po osećaju“.

## Šta je sada

- **Zbir** na vrhu: „16 serija, 5.420 kg · 1 h 5 min od prve do poslednje serije“ (`WorkoutTotals`).
- **„Prošli put (nedelja 2): 15 serija, 5.100 kg. Razlika u tonaži: +320 kg.“** Poredi se sa poslednjim odrađenim
  treningom istog dana u ranijoj nedelji istog bloka (`WorkoutComparison`). Deload je izuzet sa obe strane.
- Vežba bez serija ima oznaku **„nije odrađeno“**.
- **„Nedelja 4 je deload.“** kad je sledeći trening ovog dana u deload-u. Deload koji je pokrenuo baš ovaj
  trening već ima svoju poruku, pa se ne najavljuje dvaput.
- **Rekord uz strelicu nadole** nosi jednu rečenicu sa razlogom (`LoadDrop`): serije ispod propisa, sledeća
  nedelja traži više ponavljanja ili rezerve, ili je današnja procena mnogo iznad ranijih pa se još ne uzima.
  Kad razlog nije siguran, rečenice nema.
- **Kartica završenog treninga** nema polje za težinu, savete za unos, „Prošli put“ ni cilj po seriji. „Ispravi
  trening“ vraća unos. Vežba bez serija piše „Vežba nije odrađena.“
- Isto važi za rezime posle ispravke: zbir se čita iz ispravljenih serija.

## Odluke

- **Trajanje je od prve do poslednje serije, i tako piše.** Početak treninga se ne čuva. Nova kolona bi važila
  samo za buduće treninge, a „Započni“ se često pritisne pre presvlačenja. Bez trajanja su: jedna serija, sve
  serije za manje od pola minuta, i raspon preko pet sati (`MaxWorkoutMinutes`), što je trening ostavljen otvoren.
- **Preskočen trening zadržava karticu kakvu je imao**, jer može da se vrati na plan.
- Množina („1 serija, 2 serije, 5 serija“) je izdvojena iz ekrana plana u `shared/plural.ts`.
- Tonaža je u formatu 7.628 kg, i u istoriji, iz jedne funkcije (`shared/tonnage.ts`). Analitika i ostali brojevi
  isti format imaju od [Brojevi i datumi na srpskom](serbian-number-formats.md) (#194).

## Razlog pada je ispravljen tri puta

1. **Uživo**: prvo pravilo je krivilo težak trening kad god je progresija tražila manje. Na test nalogu je posle
   60 kg do otkaza predlog bio 2,5 kg, jer su ga držale ranije procene od oko 3 kg.
2. **Pregled**: druga verzija je iz same razlike zaključivala da su krive ranije procene. U linearnom bloku je
   120 kg x 3 dalo rekord od 136 kg, a predlog od 105 kg je izveden baš iz tog rekorda. Rečenica je tvrdila
   suprotno. Uz nju je stajala i netačna tvrdnja da težak trening spušta težinu najviše 10%: granica važi za
   ispravku ukupnog tereta, pre zaokruživanja na korak i samo dok je propis isti.

3. **Druga provera**: podatak da današnja procena nije uzeta još ne znači da je zbog toga težina pala. 90 kg na
   koraku od 10 daje 80 i iz današnje i iz ranije procene.

Sada se uzrok proverava računom: isto pravilo se pusti i sa današnjom procenom. Rekord je razlog samo ako nosi veći
deo pada, propis samo ako je spustio težinu ispod onoga što je progresija tražila, a trening samo ako ju je sama
progresija spustila. Pad manji od koraka je zaokruživanje (81 kg na koraku od 2,5), pa ne dobija razlog ni po jednom
osnovu. `LoadDropTests` to proverava na mreži pravih pravila, a ne samo na primerima.

## Šta je još pregled našao

- Preskočen trening se računao kao sledeći, pa deload iza njega nije bio najavljen. Druga provera je pokazala i
  više: progresija je **samo njemu upisivala cilj**, a trening koji stvarno sledi ostajao je bez njega, pa je i deload
  čuvao punu težinu. Preskočeni treninzi su sada na kraju spiska (`LoadNextPlansAsync`): najava, strelica i upisan
  cilj govore o istom treningu.
- Ispravka koja obriše sve serije pisala je „0 serija“ i punu negativnu razliku. Sada zbira nema.
- „Tonaža danas: +320 kg“ je razliku zvala tonažom, i u ispravci starog treninga govorila „danas“.
- „Prošli put“ je na završenom treningu stajao do osvežavanja strane, pa nestajao.
- Objašnjenje oznake TM je gledalo današnji profil, a serije svoj snimak.
- Druga funkcija za tonažu je pisala drugačije od istorije i oslanjala se na `Intl`.
- Test za savet uz nulu je prolazio naprazno, a poređenje samo unutar bloka nije imalo test.

## Testovi

Server 2374 → 2412: `WorkoutTotalsTests` (8), `LoadDropTests` (21), `SessionSummaryTests` (8, kroz pravi
`CompleteAsync`), `SessionRevisionTests` (1 nov i provera zbira). Klijent 841 → 856:
`completion-summary.spec.ts` (10), `plural.spec.ts` (1), `tonnage.spec.ts` (1, preseljen iz istorije),
`exercise-card.spec.ts` (4 nova).

Vraćeno pravilo obara svoj test: isti dan, isti blok, deload sa obe strane, najava deload-a, preskočen trening,
razlog pada (današnja procena, prednost deload-a, zaokruživanje), broj serija po vežbi, granica trajanja, zbir bez
serija; na klijentu „nije odrađeno“, najava bez duplikata, razlog samo uz rekord, kartica završenog treninga i
unos u ispravci, „Prošli put“, TM.

Uživo, 390 px, bez prelivanja: „3 serije, 900 kg · 1 h 5 min od prve do poslednje serije“ i poređenje sa nedeljom 2.
