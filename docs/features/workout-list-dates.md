# Lista treninga

Izveštaj o testiranju: lista ne kaže koji je dan za koji trening, završene nedelje guraju sledeći trening sve niže, a posle
svakog treninga lista kreće od vrha. „Unesi maksimume“ nabroji vežbe bez maksimuma, a otvori pet glavnih vežbi.

## Šta je sada

- **Uz svaki trening piše dan**, „sre, 16. 12.“. Današnji je istaknut i počinje sa „danas“.
- **Završena nedelja je jedan red**, „Nedelja 1 · 1 od 3 treninga“, i otvara se dodirom. Otvorena ostaje otvorena i posle
  povratka sa treninga.
- **Povratak sa treninga vraća isti trening na isto mesto na ekranu.**
- **„Unesi maksimume“** na vrhu ima vežbe tekućeg bloka koje maksimum nemaju.
- Svaka strana se otvara od vrha.

## Odluke

- **Završen trening nosi dan kad je odrađen, ne dan iz plana.** Datum iz plana je obećanje, a ne činjenica (runda 18), pa
  server uz plan šalje `DoneAt`: vreme završetka, a za starije treninge vreme poslednje serije. Preskočen trening nema
  takav dan, pa zadržava onaj iz plana.
- **Planirani datumi se ne pomeraju kad vežbač kasni.** Redosled određuje „Sledeći trening“, a ne kalendar.
- **Položaj se pamti kao mesto treninga na ekranu, a ne kao pomeraj strane.** Dok je trening otvoren, iznad njega ume da
  nestane napomena ili da se skupi nedelja, pa bi isti pomeraj pokazao nešto drugo. Ako se skupila baš njegova nedelja,
  važi njen red. Trening koji je završio blok vraća na vrh, gde je rezime. Pamti se samo za povratak sa treninga.
- **Spisak vežbi bez maksimuma je jedna funkcija** (`exercisesWithoutMax`) za napomenu i za ekran na koji ona vodi. Na
  tom ekranu je redosled zatečen pri otvaranju, da red ne odskoči čim se maksimum sačuva.

## Usput nađeno

- **Napomena o maksimumima je tvrdila neistinu dok se maksimumi čitaju**: do tada je nabrajala sve vežbe bloka, a kad
  čitanje ne uspe, tako je i ostajala. Komentar u kodu je tvrdio suprotno.
- **Strane se nisu otvarale od vrha.** Ruter je zadržavao pomeraj prethodne strane, pa je trening otvoren sa dna liste
  počinjao na 425. pikselu, a ekran sa maksimumima na 899, ispod vežbi na koje šalje. Uključeno je
  `scrollPositionRestoration`. Nađeno uživo; nijedan test to ne bi video, jer u njima nema visine strane.
- „1 vežbi“ i „2 vežbi“ su sada „1 vežba“ i „2 vežbe“.

## Testovi

Server 2447 → 2448: `WorkoutListDatesTests` (1). Klijent 875 → 890: ekran Trening (11), maksimumi (2), `day-label.spec.ts` (2).

Uživo, 390 px, na lokalnom test nalogu: trening planiran za 18. 12. i odrađen 23. 12. piše „danas, sre, 23. 12.“; trening
otvoren na 502. pikselu je posle povratka na 502, i dugmetom u aplikaciji i dugmetom telefona; trening i ekran sa
maksimumima se otvaraju na 0; „Napravi sledeći plan“ i dalje vodi fokus na čarobnjak.
