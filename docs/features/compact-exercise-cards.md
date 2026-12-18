# Sažete kartice vežbi

Izveštaj o testiranju, ekran treninga, tri stavke:

- trening sa 4 vežbe je oko 3.900 px na telefonu od 390 px, a ugrađeni šabloni imaju i šest vežbi;
- „Dodaj belešku“, „Zameni“ i „Ukloni“ zauzimaju tri reda po vežbi;
- rečenica „Predlog serija je podignut sa 4 na 6…“ stoji na svakoj kartici.

## Šta je sada

- **Otvorena je samo tekuća vežba.** Ostale su jedan red: naziv, upisane serije („60 kg × 8, 8, 8, 8“)
  ili, dok ih nema, propis („6 × 8–12 · 80 kg“), i broj („4/4“). Na završenom i preskočenom treningu sve
  su skupljene, a vežba bez serija piše „nije odrađeno“.
- **Tekuća vežba** (`current-exercise.ts`): polazi se od poslednje vežbe po redu koja ima bar jednu
  seriju (ne od one rađene poslednje po vremenu). Ako joj fale serije, ona je tekuća; inače prva posle
  nje kojoj fale; tek onda prva pre nje. Pravilo nije „prva u nizu kojoj fali serija“: ko svesno stane na
  tri od četiri serije i pređe dalje, ne treba da mu se stara vežba vraća posle svake nove.
- **Posle poslednje propisane serije** vežba se skupi i otvori se sledeća. Vežba koju je lifter sam
  otvorio ostaje otvorena za seriju preko predloga. Kad takva vežba dobije poslednju propisanu seriju,
  ekran se vraća na tekuću. Dok se ispravlja završen trening, tekuće vežbe nema, pa ostaje otvorena
  kartica na kojoj se ispravlja.
- **Izbor kartice se briše pri svakoj promeni stanja treninga.** Kartica otvorena tokom treninga se
  skupi kad se trening završi ili preskoči, a izbor ne oživljava kad se posle otkazanog početka trening
  ponovo započne.
- **Dodir na naziv** otvara vežbu, a dodir na naziv otvorene je skuplja. Ostaje jedna otvorena. Kartica
  koja se skupi gubi otvoren izbor zamene i izmenu serije, jer se ne vide.
- **Beleška, zamena i uklanjanje su u meniju sa tri tačke** (Material `mat-menu`: uloga `menu`,
  strelice, Escape). Sačuvana beleška i dalje stoji na kartici, sa svojim „Izmeni“, sada odmah ispod
  naziva, iznad oznaka serija, opsega i RIR-a. Polje beleške i potvrda uklanjanja ostaju u kartici i dok
  je skupljena, samo sakriveni (vidi pregled). Greška njihovog čuvanja, kad stigne dok je kartica
  skupljena, javlja se iznad kartica. Potvrda uklanjanja na koju lifter nije odgovorio zatvara se pri
  skupljanju, kao izbor zamene.
- **Obrazloženje promenjenog broja serija** je iza ikonice ⓘ u redu sa nazivom (`aria-expanded`). U redu
  sa tri oznake nije bilo mesta: na 390 px ikonica od 40 px je prelazila u nov red.

## Fokus

Kartica se skuplja dok je fokus u njoj (na „Dodaj seriju“ posle poslednje serije). To dugme nestaje, pa
bi fokus pao na stranu. Zato ide na naziv te vežbe: isto dugme stoji i na skupljenoj kartici. Samo ako je
fokus bio u kartici: Safari dodirom ne daje fokus dugmetu, pa je posle dodira na naziv druge vežbe fokus
na strani, i fokus na skupljenoj kartici bi pomerio stranu sa vežbe koja se upravo otvorila. Fokus koji
je već negde drugde se ne dira. Stavka menija vodi fokus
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
- `workout-session.spec.ts`, „sažete kartice“ (11): samo tekuća je otvorena, prelaz posle poslednje
  serije, serija preko predloga, povratak na tekuću, ispravka završenog treninga, preskakanje posle
  izbora, izbor posle otkazanog početka, skupljanje dodirom, prekid izmene i zamene, istorija.
- `exercise-card.spec.ts`, „sažeta kartica i meni“ (15): red, propis i „nije odrađeno“, ikonica ⓘ, stavke
  menija, fokus za belešku, zamenu, uklanjanje i skupljanje (i kad fokus nije bio u kartici), beleška i
  uklanjanje koji prežive skupljanje, potvrda koja se zatvara, greška koja ide ekranu.
- Postojeći testovi koji su tražili dugmad na kartici sada idu kroz meni (`card-menu.testing.ts`).
  Testovi pomagala otvaraju prvu karticu. Bez toga bi „ne piše ploče na završenom treningu“ prolazio i
  kad bi ih pisao, jer je kartica skupljena.

Svaki deo je vraćen i odgovarajući test je pao: povratak na tekuću (1), `===` umesto `>=` za seriju preko
predloga (1), čišćenje pri skupljanju (2), fokus pri skupljanju (1), dugme „Dodaj belešku“ na kartici (1),
fokus posle odustajanja od beleške (1) i od uklanjanja (1), pravilo „prva kojoj fali“ (2: test pravila i
test ekrana koji se vraća na tekuću).

Jedno merenje je ispalo drugačije od očekivanja: isključeno vraćanje fokusa u meniju
(`matMenuTriggerRestoreFocus="false"`) nije oborilo nijedan test. Material vraća fokus na tri tačke pre
nego što stavka pomeri fokus dalje, a stavka ga pomera tek posle iscrtavanja. Isključivanje je bilo
suvišno, pa je uklonjeno. Escape sada vraća fokus Material, provereno uživo.

Jedna grana je uklonjena pre merenja: „serija koja se menja drži svoju karticu otvorenom“. Do nje ne vodi
nijedan put, jer skupljanje kartice već prekida izmenu, pa bi revert prošao zeleno.

## Šta je pregled našao

Tri ugla (stanje kartica, pristupačnost i telefon, testovi i dokumentacija), pa provera svakog nalaza.

Potvrđeno i ispravljeno, svaka ispravka obara svoj test kad se vrati:

- **Beleška se gubila kad se kartica skupi.** Polje beleške je bilo u telu kartice, pa ga je skupljanje
  uništavalo, a sačuvana beleška je živela samo u njemu: ekran ne menja `exerciseNote` posle čuvanja.
  Posle ponovnog otvaranja kartica je pokazivala staru belešku, a otkucan tekst se gubio bez reči.
- **Uklanjanje koje čeka server se gubilo** ako se kartica skupi pre odgovora: uništena komponenta ne
  šalje događaj, pa je ekran zadržavao vežbu koju je server već uklonio. Oba se rešavaju isto: polje
  beleške i potvrda uklanjanja ostaju u kartici i dok je skupljena, sakriveni (2 testa padaju bez toga).
- **Ispravka završenog treninga** je skupljala karticu posle poslednje serije, jer je ekran tražio tekuću
  vežbu, a završen trening je nema (1).
- **Kartica otvorena tokom treninga** ostajala je otvorena posle završetka ili preskakanja (1).
- **Safari**: fokus na skupljenoj kartici pomerao je stranu posle dodira na naziv druge vežbe (1).
- **Uputstvo je pogrešno opisivalo pravilo** („posle one koju si poslednju radio“, „ne vraća te na nju“),
  a ova beleška je brojala 1 umesto 2 testa za pravilo.
- **Dva testa izmene bloka i test ploča za mašinu proveravali su manje nego pre**: gledali su jednu karticu
  ili skupljenu karticu. Sada gledaju svaku.

Odbačeno: da je odbijena serija na skupljenoj kartici nevidljiva. Red je ne označava, ali traka iznad
ekrana („Serije na telefonu … neprihvaćenih“) imenuje vežbu i nudi „Pokušaj ponovo“ i „Odbaci“. Odbačeno je
i da dupli dodir na „Dodaj seriju“ pogađa sledeću karticu: zavisi od rasporeda, i nije pokazano.

## Druga provera

Provera samo ispravki našla je jednu ozbiljnu stvar: izmene uputstva i ove beleške nisu bile u commitu
ispravki. Napisane su posle privremenog commita, a pri spajanju commitova nisu ponovo dodate, dok je poruka
commita tvrdila da je uputstvo ispravljeno. Sada su u commitu.

Ostalo, sve ispravljeno, svaka ispravka obara svoj test kad se vrati:

- izbor kartice je zanemarivan u drugom stanju, a nije brisan, pa je posle otkazanog početka i novog
  početka oživljavao; sada se briše pri promeni stanja (`linkedSignal`, 2);
- potvrda uklanjanja na koju lifter nije odgovorio ostajala je u skupljenoj kartici i čekala (1);
- greška uklanjanja ili beleške koja stigne dok je kartica skupljena nije se videla ni čula; sada ide
  iznad kartica, a na otvorenoj kartici ostaje na svom mestu, bez dvostruke poruke (1 i 1);
- beleška je prešla iznad oznaka; to je sada zapisano gore.
