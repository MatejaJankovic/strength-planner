# Sažete kartice vežbi

Izveštaj o testiranju, ekran treninga, tri stavke:

- trening sa 4 vežbe je oko 3.900 px na telefonu od 390 px, a ugrađeni šabloni imaju i šest vežbi;
- „Dodaj belešku“, „Zameni“ i „Ukloni“ zauzimaju tri reda po vežbi;
- rečenica „Predlog serija je podignut sa 4 na 6…“ stoji na svakoj kartici.

## Šta je sada

- **Otvorena je samo tekuća vežba.** Ostale su jedan red: naziv, upisane serije („60 kg × 8, 8, 8, 8“)
  ili, dok ih nema, propis („6 × 8–12 · 80 kg“), i broj („4/4“). Na završenom i preskočenom treningu sve
  su skupljene, a vežba bez serija piše „nije odrađeno“.
- **Tekuća vežba** (`current-exercise.ts`): ona sa najdaljom upisanom serijom, ako joj fale serije; inače
  prva sledeća kojoj fale; tek onda prva pre nje. Pravilo nije „prva u nizu kojoj fali serija“: ko svesno
  stane na tri od četiri serije i pređe dalje, ne treba da mu se stara vežba vraća posle svake nove.
- **Posle poslednje propisane serije** vežba se skupi i otvori se sledeća. Vežba koju je lifter sam
  otvorio ostaje otvorena za seriju preko predloga. Kad takva vežba dobije poslednju propisanu seriju,
  ekran se vraća na tekuću.
- **Dodir na naziv** otvara vežbu, a dodir na naziv otvorene je skuplja. Ostaje jedna otvorena. Kartica
  koja se skupi gubi otvoren izbor zamene i izmenu serije, jer se ne vide.
- **Beleška, zamena i uklanjanje su u meniju sa tri tačke** (Material `mat-menu`: uloga `menu`,
  strelice, Escape). Sačuvana beleška i dalje stoji na kartici, sa svojim „Izmeni“.
- **Obrazloženje promenjenog broja serija** je iza ikonice ⓘ u redu sa nazivom (`aria-expanded`). U redu
  sa tri oznake nije bilo mesta: na 390 px ikonica od 40 px je prelazila u nov red.

## Fokus

Kartica se skuplja dok je fokus u njoj (na „Dodaj seriju“ posle poslednje serije). To dugme nestaje, pa
bi fokus pao na stranu. Zato ide na naziv te vežbe: isto dugme stoji i na skupljenoj kartici. Fokus koji
je već negde drugde se ne dira, na primer posle dodira na naziv druge vežbe. Stavka menija vodi fokus
dalje: na polje beleške, na izbor zamene, na objašnjenje uklanjanja. Kad se tu odustane, fokus se vraća
na tri tačke.

## Izmereno

Test nalog, Day A sa šest vežbi, širina 390 px:

| | pre | posle |
|---|---|---|
| trening u toku | 5.572 px | 1.619 px |
| planiran trening | 3.660 px | 1.259 px |
| otvorena kartica u toku | 788 px | 667 px |
| skupljena kartica | — | 58 px |

Na 320 px nema prelivanja, a dugi redovi se skraćuju trotačkom.

## Testovi

- `current-exercise.spec.ts` (8): pravilo tekuće vežbe.
- `workout-session.spec.ts`, „sažete kartice“ (8): samo tekuća je otvorena, prelaz posle poslednje
  serije, serija preko predloga, povratak na tekuću, skupljanje dodirom, prekid izmene i zamene, istorija.
- `exercise-card.spec.ts`, „sažeta kartica i meni“ (10): red, propis i „nije odrađeno“, ikonica ⓘ, stavke
  menija, fokus za belešku, zamenu, uklanjanje i skupljanje.
- Postojeći testovi koji su tražili dugmad na kartici sada idu kroz meni (`card-menu.testing.ts`).
  Testovi pomagala otvaraju prvu karticu. Bez toga bi „ne piše ploče na završenom treningu“ prolazio i
  kad bi ih pisao, jer je kartica skupljena.

Svaki deo je vraćen i odgovarajući test je pao: povratak na tekuću (1), `===` umesto `>=` za seriju preko
predloga (1), čišćenje pri skupljanju (2), fokus pri skupljanju (1), dugme „Dodaj belešku“ na kartici (1),
fokus posle odustajanja od beleške (1) i od uklanjanja (1), pravilo „prva kojoj fali“ (1).

Jedno merenje je ispalo drugačije od očekivanja: isključeno vraćanje fokusa u meniju
(`matMenuTriggerRestoreFocus="false"`) nije oborilo nijedan test. Material vraća fokus na tri tačke pre
nego što stavka pomeri fokus dalje, a stavka ga pomera tek posle iscrtavanja. Isključivanje je bilo
suvišno, pa je uklonjeno. Escape sada vraća fokus Material, provereno uživo.

Jedna grana je uklonjena pre merenja: „serija koja se menja drži svoju karticu otvorenom“. Do nje ne vodi
nijedan put, jer skupljanje kartice već prekida izmenu, pa bi revert prošao zeleno.
