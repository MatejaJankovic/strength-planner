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
  server uz plan šalje `DoneAt`: vreme poslednje serije ili završetka, šta je ranije. Isto pravilo sada koristi i istorija
  (`HistoryDate.DoneAt`). Preskočen trening nema takav dan, pa zadržava onaj iz plana.
- **Planirani datumi se ne pomeraju kad vežbač kasni.** Redosled određuje „Sledeći trening“, a ne kalendar.
- **Položaj se pamti kao mesto treninga na ekranu, a ne kao pomeraj strane.** Dok je trening otvoren, iznad njega ume da
  nestane napomena ili da se skupi nedelja, pa bi isti pomeraj pokazao nešto drugo. Ako se skupila baš njegova nedelja,
  važi njen red. Trening koji je završio blok vraća na vrh, gde je rezime. Važi samo za povratak sa baš tog
  treninga.
- **Lista se vraća čim se pojavi, i još jednom kad stigne ono iznad nje**, osim ako je vežbač u međuvremenu dodirnuo ekran.
- **Spisak vežbi bez maksimuma je jedna funkcija** (`exercisesWithoutMax`) za napomenu i za ekran na koji ona vodi. Na
  tom ekranu je redosled zatečen pri otvaranju, da red ne odskoči čim se maksimum sačuva.

## Usput nađeno

- **Napomena o maksimumima je tvrdila neistinu dok se maksimumi čitaju**: do tada je nabrajala sve vežbe bloka, a kad
  čitanje ne uspe, tako je i ostajala. Komentar u kodu je tvrdio suprotno.
- **Strane se nisu otvarale od vrha.** Ruter je zadržavao pomeraj prethodne strane, pa je trening otvoren sa dna liste
  počinjao na 425. pikselu, a ekran sa maksimumima na 899, ispod vežbi na koje šalje. Uključeno je
  `scrollPositionRestoration`. Nađeno uživo; nijedan test to ne bi video, jer u njima nema visine strane.
- „1 vežbi“ i „2 vežbi“ su sada „1 vežba“ i „2 vežbe“.

## Šta je pregled našao

- Trening odrađen u sredu, a završen u četvrtak (bez veze se ne može završiti dok serije ne odu) nosio je četvrtak, i
  još „danas“. Ista greška je od runde 18 stajala i u istoriji.
- Lista se vraćala na mesto tek kad stignu i maksimumi i rezime, pa je na sporoj vezi umela da povuče stranu vežbaču koji
  je već skrolovao.
- Zapamćeno mesto je važilo i posle treninga otvorenog iz istorije, a trošilo se na ekranu sa greškom, pa posle „Pokušaj
  ponovo“ mesta više nije bilo.
- Test za dan bez sata nije mogao da padne na CI-ju, koji radi u UTC-u.
- Rečenica na ekranu sa maksimumima bi posle čuvanja postala netačna, a uvod u uputstvu je opisivao staru listu.

## Testovi

Server 2447 → 2450: `WorkoutListDatesTests` (1), `HistoryDateTests` (2). Klijent 875 → 894: ekran Trening (15), maksimumi (2), `day-label.spec.ts` (2).

Uživo, 390 px, na lokalnom test nalogu: trening planiran za 18. 12. i odrađen 23. 12. piše „danas, sre, 23. 12.“; trening
otvoren na 502. pikselu je posle povratka na 502, i dugmetom u aplikaciji i dugmetom telefona; trening i ekran sa
maksimumima se otvaraju na 0; „Napravi sledeći plan“ i dalje vodi fokus na čarobnjak.
