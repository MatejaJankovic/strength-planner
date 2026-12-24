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
- **Broj koji je vežbač sam upisao u šablon ostaje**, i kad je veći od granice. Talas ga samo ne diže.
- **Granica se pamti uz plan** (`ExercisePlan.MaxSets`). Predlog serija se računa ponovo posle svakog završenog treninga, pa bi
  granica pročitana iz pravila prekrojila blok koji je u toku. Zatečeni planovi imaju upisano 6.
- **Blok održavanja ima 5**, kao hipertrofija: cilja MEV, a napredni do njega sa dve izolacije nedeljno ne stiže sa 4.
- **Polazni broj serija** se posle deload-a zbog umora čita iz nedelje koju granica nije skratila, jer nedelja sa 4 serije
  ne kaže da li bi ih bez granice bilo 5.

Opseg preko 12 ponavljanja i dalje postoji: nose ga ranije napravljeni blokovi, a izolacija u ličnom šablonu sme do 20.

## Cena

- **Lake bučice duže čekaju korak.** U 8–12 uz RIR 1 korak od 2 kg staje tek od 16 kg. Ispod toga kartica i dalje pokazuje
  duži cilj (za 8 kg to je 17 ponavljanja), da težina ne skoči na nešto što vežbač ne može da izvede.
- **Neki mišići su češće ispod minimuma (MEV).** Kod naprednog u bloku snage na Upper/Lower to su bočni deltoid i listovi (8
  uz 10) i biceps (7 do 9 uz 10), a u hipertrofiji gornja leđa (5,5 uz 6). Spisak po šablonu drže testovi, a uputstvo ga
  navodi.

Gornja leđa naprednog nedostaju zato što u hipertrofiji dobija jednu složenu vežbu po treningu, pa na Upper danima nema
veslanja. To je sledeća stavka plana.

## Migracija

`AddMaxSetsToExercisePlans` dodaje kolonu sa vrednošću 6 za postojeće redove. EF je predložio 0, a sa nulom balansiranje u bloku
koji je u toku više nijednu vežbu ne bi moglo da podigne iznad propisa.
