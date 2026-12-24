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
- **Laka bučica ne dobija korak koji nije zaradila.** Kad sledeća nedelja ima drugi propis, težina se izvodi iz maksimuma. Za
  lake tegove je to značilo skok zaokruživanjem: 8 kg, dve nedelje po 12 ponavljanja, pa u trećoj 10 kg i samo četiri
  ponavljanja. Izolacije sa 10–20 to nisu osećale, jer iznad 12 ponavljanja težina ide iz samog treninga. Sada tako ide i kad korak
  ne staje u propis, i kad se trening završi i kad je prethodni preskočen. Ako sledeća nedelja ima više dno opsega (obrnut
  blok), uzima se lakša od dve težine. To važi i za lake složene vežbe u opsegu 8–12, kod kojih je greška postojala i ranije.

Opseg preko 12 ponavljanja i dalje postoji: nose ga ranije napravljeni blokovi, a izolacija u ličnom šablonu sme do 20.

## Cena

- **Lake bučice duže čekaju korak.** U 8–12 uz RIR 1 korak od 2 kg staje tek od 16 kg. Ispod toga kartica i dalje pokazuje
  duži cilj (za 8 kg to je 17 ponavljanja), da težina ne skoči na nešto što vežbač ne može da izvede.
- **Neki mišići su češće ispod minimuma (MEV).** Kod naprednog u bloku snage na Upper/Lower to su bočni deltoid i listovi (8
  uz 10) i biceps (7 do 9 uz 10), a u hipertrofiji gornja leđa (5 do 5,5 uz 6). Spisak po šablonu drže testovi, a uputstvo ga
  navodi.

Gornja leđa naprednog nedostaju zato što u hipertrofiji dobija jednu složenu vežbu po treningu, pa na Upper danima nema
veslanja. To je sledeća stavka plana.

## Migracija

`AddMaxSetsToExercisePlans` dodaje kolonu koja sme da bude prazna, i postojeći redovi ostaju prazni. Prva verzija im je upisivala
6, najveći broj do koga balansiranje diže. Pregled je pokazao da to nije isto: vežba kojoj je vežbač sam dao 8 serija bi u
nedelji oslobođenoj od deload-a pala na 6.
