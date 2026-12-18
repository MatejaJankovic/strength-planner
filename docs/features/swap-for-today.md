# Zamena vežbe samo za ovaj trening

Izveštaj o testiranju, ekran treninga: zamena vežbe (#111) važi do kraja bloka. Kad je sprava danas
zauzeta, to je pogrešan alat. Lifter bi morao da zameni vežbu, pa sledeće nedelje da je vrati.

## Šta je sada

- Izbor zamene ima dva dugmeta: **„Samo za ovaj trening“** i **„Do kraja bloka“**.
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
  - vežba bloka se ne nudi za dodavanje u trening u kome je danas zamenjena;
  - granica vežbi u danu broji planove, a ne vežbe koje trening pamti.
- **Druga zamena istog dana** (Front Squat, pa Pause Squat) i dalje pamti prvobitnu vežbu bloka.
- **Kasniji trening sa svojom zamenom samo za taj dan** zadržava je kad se vežba bloka promeni do kraja
  bloka, a mesto prelazi na novu vežbu bloka. Povratak tog dana vraća nju.
- **Povratak izabran kao „do kraja bloka“** je isti povratak. Ostalim treninzima se ne briše težina koju je
  progresija upisala.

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

- Server 2357 → 2369:
  - `ExerciseSubstitutionServiceTests`, 8 novih: samo ovaj trening, ponuda povratka, povratak sa težinom,
    povratak kao „do kraja bloka“, druga zamena, zamena do kraja bloka iz današnje, kasnija zamena samo za
    taj dan, naziv na ekranu treninga;
  - `BlockEditServiceTests`, 3: uklanjanje mesta, dodavanje vežbe bloka, granica dana;
  - `SessionCompletionTests`, 1: završetak ne dira vežbu bloka sledeće nedelje.
- Klijent 836 → 838: zamena samo za ovaj trening (šalje obim, najava, oznaka) i povratak (jedno dugme za
  vežbu bloka, oba obima za drugu vežbu).

Vraćeno pravilo i koliko testova obori:

| Pravilo | Pada |
|---|---|
| zamena do kraja bloka traži po današnjoj vežbi | 1 |
| povratak ne vraća težinu | 2 |
| povratak „do kraja bloka“ briše težine ostalim treninzima | 1 |
| kasnija zamena samo za taj dan se ne prilagođava | 1 |
| vežba bloka se ne nudi za povratak | 3 |
| druga zamena prepisuje vežbu bloka | 1 |
| uklanjanje po današnjoj vežbi | 1 |
| vežba bloka se nudi za dodavanje | 1 |
| granica dana broji vežbe, ne planove | 1 |
| klijent: nema dugmeta „Vrati“ | 1 |
| klijent: obim se ne šalje | 3 |
| klijent: nema oznake „Danas umesto“ | 1 |

## Provereno uživo

Test nalog, Day A: Bench Press → Dumbbell Bench Press samo za ovaj trening. Kartica piše „Danas umesto:
Bench Press“. U aktivnom bloku nedelje 2–4 i dalje imaju Bench Press. Zatim je „Vrati Bench Press“ vratio
vežbu, sa težinom 2,5 kg kao pre zamene.
