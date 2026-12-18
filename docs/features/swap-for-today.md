# Zamena vežbe samo za ovaj trening

Izveštaj o testiranju, ekran treninga: zamena vežbe (#111) važi do kraja bloka. Kad je sprava danas
zauzeta, to je pogrešan alat. Lifter bi morao da zameni vežbu, pa sledeće nedelje da je vrati.

## Šta je sada

- Dok trening traje, izbor zamene ima dva dugmeta: **„Samo za ovaj trening“** i **„Do kraja bloka“**.
  Pre početka treninga nudi se samo zamena do kraja bloka, a server zamenu samo za jedan trening na
  treningu koji nije počeo odbija (razlog je u delu o pregledu).
- **Zamena se poništava kad se trening vrati na plan** („Otkaži početak“) **ili zabeleži kao preskočen**
  (završen bez ijedne serije; `OneSessionSwaps`). Zamena samo za jedan trening tako postoji samo u
  treningu u toku i u odrađenom.
- Zamena samo za jedan trening ne balansira nedelju ponovo. Trening u toku ne ulazi u raspodelu serija
  (`WeeklySetPlanner` gleda planirane treninge i odrađene serije), a propis nedelje se čita po vežbi bloka.
- **Samo za ovaj trening** menja samo taj trening. Plan pamti vežbu bloka koju je zamenio
  (`ExercisePlan.ReplacedExerciseId`) i njenu ciljnu težinu (`ReplacedTargetWeightKg`). Ostali treninzi
  bloka i deload je zadržavaju.
- Kartica piše **„Danas umesto: Bench Press“**.
- **Povratak**: dok je vežba danas zamenjena, ponuda zamena nudi i vežbu bloka. Njen izbor daje jedno
  dugme, „Vrati Bench Press“, koje poništava zamenu i vraća težinu koju je vežba imala pre nje.
- **Mesto u danu pripada vežbi bloka.** Zato:
  - pravilo zamene se pita za vežbu bloka, ne za današnju zamenu;
  - zamena do kraja bloka iz danas zamenjenog treninga traži ostale treninge po vežbi bloka;
  - uklanjanje uklanja mesto do kraja bloka, i današnju zamenu i vežbu bloka u ostalim treninzima;
  - vežba bloka se ne nudi za dodavanje u trening u kome je danas zamenjena, ni za zamenu na drugom mestu
    istog treninga;
  - osnovna nedelja bloka, iz koje se računa cilj volumena svih nedelja, čita se po vežbi bloka;
  - granica vežbi u danu broji planove, a ne vežbe koje trening pamti.
- **Druga zamena istog dana** (Front Squat, pa Pause Squat) i dalje pamti prvobitnu vežbu bloka.
- **Povratak izabran kao „do kraja bloka“** je isti povratak. Ostalim treninzima se ne briše težina koju je
  progresija upisala.
- Današnja zamena ne može odmah da postane zamena do kraja bloka: ponuda ne sadrži vežbu koja je već u
  treningu. Ide se preko „Vrati“, pa „Do kraja bloka“.

## Šta posle završetka treninga

Završetak traži plan sledeće nedelje po vežbi treninga (`SessionOutcomes.LoadNextPlansAsync`). Zamenska
vežba sledeće nedelje ne postoji, pa njena težina ne prelazi na vežbu bloka. Vežba bloka sledeće nedelje
zadržava ono što je imala, kao posle preskočenog treninga: ovaj trening o njoj ništa nije rekao. Procena
maksimuma zamenske vežbe se upisuje, jer su to stvarne serije te vežbe. Za to nije pisan novi kod;
`Completing_AOneDaySwap_LeavesTheBlockExerciseOfNextWeekAlone` to drži.

## Migracija

`AddOneSessionExerciseSwap`: dve kolone koje smeju biti prazne i strani ključ ka `Exercises` sa
`Restrict`, kao glavna veza plana ka vežbi. Postojeći redovi ostaju prazni, pa nema popunjavanja.
Primenjena na dev bazu. Izvoz podataka čita sve kolone plana, pa ih nosi bez izmene.

## Testovi

- Server 2357 → 2374:
  - `ExerciseSubstitutionServiceTests`, 10 novih: samo ovaj trening, ponuda povratka, povratak sa težinom,
    povratak kao „do kraja bloka“, druga zamena, zamena do kraja bloka iz današnje, naziv na ekranu
    treninga, odbijanje pre početka treninga, vežba zamenjena na drugom mestu, osnovna nedelja;
  - `BlockEditServiceTests`, 3: uklanjanje mesta, dodavanje vežbe bloka, granica dana;
  - `SessionCompletionTests`, 3: završetak ne dira vežbu bloka sledeće nedelje; otkazan početak i
    završetak bez ijedne serije poništavaju zamenu;
  - `AccountDeletionTests`: nova veza ka vežbi je `Restrict`, kao ostale na kojima počiva red brisanja
    naloga.
- Klijent 836 → 841: zamena samo za ovaj trening, povratak, samo „do kraja bloka“ pre početka,
  „Menjam…“ na pritisnutom dugmetu, oznaka na završenom treningu.

Vraćeno pravilo i koliko testova obori:

| Pravilo | Pada |
|---|---|
| zamena do kraja bloka traži po današnjoj vežbi | 1 |
| povratak ne vraća težinu | 2 |
| povratak „do kraja bloka“ briše težine ostalim treninzima | 1 |
| vežba bloka se ne nudi za povratak | 3 |
| druga zamena prepisuje vežbu bloka | 1 |
| uklanjanje po današnjoj vežbi | 1 |
| vežba bloka se nudi za dodavanje | 1 |
| granica dana broji vežbe, ne planove | 1 |
| osnovna nedelja po današnjoj vežbi | 1 |
| vežba zamenjena na drugom mestu se nudi | 1 |
| zamena samo za jedan trening pre početka | 1 |
| ni otkazan početak ni završetak bez serije ne poništavaju zamenu | 2 |
| klijent: nema dugmeta „Vrati“ | 1 |
| klijent: obim se ne šalje | 3 |
| klijent: nema oznake „Danas umesto“ | 1 |
| klijent: obim samo za jedan trening pre početka | 3 |
| klijent: „Menjam…“ na drugom dugmetu | 1 (i 4 iza njega, zbog otvorenog zahteva) |
| klijent: oznaka upućuje na zamenu i na završenom treningu | 1 |

## Provereno uživo

Test nalog, Day A: Bench Press → Dumbbell Bench Press samo za ovaj trening. Kartica piše „Danas umesto:
Bench Press“. U aktivnom bloku nedelje 2–4 i dalje imaju Bench Press. Zatim je „Vrati Bench Press“ vratio
vežbu, sa težinom 2,5 kg kao pre zamene.

Posle ispravki, opet uživo: pre početka treninga nudi se samo „Zameni do kraja bloka“. Kad trening počne,
nude se oba obima. Bench Press je zamenjen samo za taj trening, a „Otkaži početak“ ga je vratio.

## Šta je pregled našao

Tri ugla, pa provera svakog nalaza. Sve potvrđeno je ispravljeno:

- **Ista vežba je mogla dvaput u trening.** Ponuda zamena nije znala za vežbu bloka koja je na drugom
  mestu danas zamenjena, pa ju je nudila drugom mestu, a povratak prvog ju je onda duplirao. Progresija
  bi tada za nju sledeće nedelje računala iz serija drugog mesta.
- **Zamena u osnovnoj nedelji je pomerala cilj volumena celog bloka.** Osnovna nedelja se čitala po
  današnjoj vežbi, pa su sekundarni mišići zamene postajali osnova za sve nedelje.
- **Zapamćena težina je mogla da zastari.** Progresija, deload, nov maksimum i ispravka upisuju težinu
  po vežbi plana i prolaze pored zamenjenog plana. Zamena na budućem treningu je slala progresiju u
  pogrešnu nedelju, a „Vrati“ je mogao da vrati težinu koja više ne važi. Umesto da svako od tih pravila
  nauči za zamenu, zamena samo za jedan trening sada ide samo dok trening traje, a poništava se kad se
  trening vrati na plan ili zabeleži kao preskočen. Osvežavanje posle novog maksimuma dira samo planirane
  i preskočene treninge.
  Ispravka važi samo dok je sledeći trening tog dana još planiran, pa je zatvorena čim taj trening počne.
  Progresija upisuje u sledeći trening istog dana koji nije završen, pa trening u toku dobija upis samo
  kad su treninzi rađeni van redosleda (vidi dole).
- **Oznaka „Danas umesto“ upućivala je na zamenu i kad je zamene više nema** (završen trening, upisana
  serija).
- **„Menjam…“ je pisalo na dugmetu „Samo za ovaj trening“ i kad je pritisnuto drugo.**
- **Nova veza ka vežbi nije bila u testu reda brisanja naloga.**

Grana za kasniji trening sa svojom zamenom samo za taj dan je uklonjena, zajedno sa testom. Planirani
treninzi takvu zamenu više ne mogu da imaju.

Ostaje: ako se treninzi rade van redosleda (trening sledeće nedelje istog dana počne, sa zamenom samo za
njega, pre nego što je ovonedeljni završen), završetak ovonedeljnog traži plan sledeće nedelje po vežbi.
Zato upiše težinu vežbe bloka u nedelju posle one sa zamenom, a „Vrati“ u treningu sa zamenom vraća
težinu zapamćenu pri zameni. U uputstvu to nije, jer zahteva da se treninzi istog dana rade obrnutim
redom.

## Druga provera

Provera samo ispravki našla je dve stvari, obe potvrđene:

- **Zamena je mogla da ostane u preskočenom treningu.** Trening u toku koji se završi bez ijedne serije
  beleži se kao preskočen, a preskočen trening prepisuje osvežavanje posle novog maksimuma, po vežbi
  plana. Zapamćena težina bi tako opet zastarela, pa bi je vraćanje preskočenog treninga na plan
  vratilo. Zamena se sada poništava već kad se trening zabeleži kao preskočen. Poništavanje pri vraćanju
  preskočenog treninga na plan je time postalo suvišno i uklonjeno je, a `UnskipAsync` je opet kakav je bio.
- **Ponovno balansiranje posle poništavanja nije imalo test.** Merenjem se pokazalo da ga nijedan test ne
  može videti, jer ništa nije menjalo: planer serija ne gleda trening u toku. Isto važi za balansiranje
  posle zamene samo za jedan trening. Oba su uklonjena. Test koji je trebalo da čuva nedelju takođe je
  uklonjen, jer nije padao ni kad se vrate i čitanje nedelje po današnjoj vežbi i balansiranje:
  pregib u Day B je već stajao na granici pomeranja.
