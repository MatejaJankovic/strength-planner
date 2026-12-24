# Izolacije: manje serija i ponavljanja

Vlasnik je iz izmerenih varijanti ([Serije i ponavljanja: merenje pre odluke](sets-and-reps-analysis.md)) izabrao dve
granice za izolacije u ugrađenim šablonima:

| | Do sada | Sada |
|---|---|---|
| Najviše serija, blok snage | 6 | **4** |
| Najviše serija, ostali blokovi | 6 | **5** |
| Opseg ponavljanja | 10–20 | **8–12** |

Njegov slučaj (napredni, snaga, Upper/Lower 4 dana, linearno), kroz pravi generator: peta nedelja ima 96 serija umesto 120,
najduži trening 25 umesto 31, a izolacije najviše 4 × 6–10 umesto 6 × 8–18. Glavna dizanja su ista.

## Kako radi

- **Granica važi i za propis i za balansiranje.** Talas linearnog bloka diže sve vežbe za seriju u 4. i 5. nedelji; izolacija
  sada staje na svojoj granici, a glavna dizanja i dalje rastu.
- **Broj koji je vežbač sam upisao u šablon ostaje**, i kad je veći od granice. Talas ga samo ne diže. Složene vežbe i vežbe na
  vreme nemaju svoju granicu, pa im talas ostaje ceo.
- **Granica se pamti uz plan** (`ExercisePlan.MaxSets`). Predlog serija se računa ponovo posle svakog završenog treninga, pa bi
  granica pročitana iz pravila prekrojila blok koji je u toku. Zatečeni planovi nemaju upisanu granicu, pa rade kao i do sada.
- **Blok održavanja ima 5**, kao hipertrofija: cilja MEV, a napredni do njega sa dve izolacije nedeljno ne stiže sa 4.
- **Težina iz maksimuma se zaokružuje naniže**, za sve vežbe: početna, i kad sledeća nedelja ima drugi propis. Vidi ispod.

Opseg preko 12 ponavljanja i dalje postoji: nose ga ranije napravljeni blokovi, a izolacija u ličnom šablonu sme do 20.

## Zašto je u istoj izmeni i zaokruživanje

Dok su izolacije išle 10–20, njihova težina se između nedelja nosila iz samog treninga, jer serije preko 12 ponavljanja ne
upisuju procenu maksimuma. Sa 8–12 idu istim putem kao složene vežbe: iz maksimuma i propisa sledeće nedelje, zaokruženo na
**najbliži** korak. Na šipci to pomera težinu za manje od jednog ponavljanja, a na bučici za ceo propis: 8 kg, dve nedelje po 12
ponavljanja, pa 9 kg iz računa postaje 10, i ostaju četiri ponavljanja u opsegu 8–12.

Prvi pokušaj je bio posebno pravilo za lake tegove. Pregledi su redom nalazili mesta na kojima ne važi (trening otvoren posle
preskočenog, obrnut blok, zamena vežbe za jedan trening, težine odmah iznad granice), jer je krpilo posledicu. Uzrok je što se
broj koji je **najviše što procena dozvoljava** zaokruživao naviše. Zato se sada zaokružuje naniže, a posebnog pravila nema.

Zaokruživanje naniže ne sme da uzme ono što je već zarađeno, pa tri težine stoje i kad račun da manje
(`NextWeekLoad.StandingLoad`):

- **podignuta težina između dva koraka** (32,5 kg na mašini od 5), dok je maksimum dozvoljava;
- **korak koji je progresija upravo dala**, dok sledeća nedelja ne traži više ponavljanja ili veću rezervu. Izuzetak je uzak
  opseg (5×5, 3–4): tamo korak nosi rezerva, a ona ništa ne govori o drugom propisu;
- **težina koja čeka preskočen trening**, ili trening u kome je vežba bila zamenjena samo za taj put. Nov maksimum ili
  test-serija koju je vežbač sam uneo ima prednost.

Izmereno pravim `ProgressionEngine` i `NextWeekLoad` kroz godinu dana blokova 8–12, maksimumi od 40 do 200 kg na koraku od 2,5 kg.
Pretpostavke modela: vežbač napreduje 0,25% nedeljno i slabi 2% po seriji.

| Blok | Serija do otkaza | Serija ispod dna opsega | Težina, % maksimuma |
|---|---|---|---|
| Ravan, 4 serije | 42,6% → 34,0% | 14,8% → 8,1% | 74,2 → 73,7 |
| Linearan, 4 serije | 58,4% → 45,0% | 33,9% → 23,1% | 76,6 → 75,6 |

Ostatak dolazi od umora između serija, koji propis ovde ne računa. Rešeno posebno: [popust za broj
serija](set-fatigue-allowance.md).

Usput je ispravljen i deload posle preskočene nedelje: ekran ga je računao iz maksimuma i RIR-a deload-a, pa je u bloku održavanja
ostajala skoro puna težina. Sada je 90% onoga što bi isti dan dobio kao trenažan, kao i kad je nedelja odrađena.

## Cena

- **Lake bučice duže čekaju korak.** U 8–12 uz RIR 1 korak od 2 kg staje tek od 16 kg. Ispod toga kartica i dalje pokazuje
  duži cilj (za 8 kg to je 17 ponavljanja), da težina ne skoči na nešto što vežbač ne može da izvede.
- **Neki mišići su češće ispod minimuma (MEV).** Kod naprednog u bloku snage na Upper/Lower to su bočni deltoid i listovi (8
  uz 10) i biceps (7 do 9 uz 10), a u hipertrofiji gornja leđa (5 do 5,5 uz 6). Spisak po šablonu drže testovi, a uputstvo ga
  navodi.

Gornja leđa naprednog nedostaju zato što u hipertrofiji dobija jednu složenu vežbu po treningu, pa na Upper danima nema
veslanja. Ispravljeno odmah posle: [dve složene vežbe](advanced-two-compounds.md).

## Migracija

`AddMaxSetsToExercisePlans` dodaje kolonu koja sme da bude prazna, i postojeći redovi ostaju prazni. Prva verzija im je upisivala
6, najveći broj do koga balansiranje diže. Pregled je pokazao da to nije isto: vežba kojoj je vežbač sam dao 8 serija bi u
nedelji oslobođenoj od deload-a pala na 6.
