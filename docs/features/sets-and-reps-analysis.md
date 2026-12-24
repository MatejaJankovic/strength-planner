# Koliko serija i ponavljanja plan traži: merenje pre odluke

Vlasnik: „Zašto neke vežbe predlažu previše serija i previše ponavljanja? Koliko znam, 10–20 ponavljanja po vežbi je jako
puno.“ Dogovor je bio da se prvo izmeri, pa da on izabere brojeve. **Ova beleška ne menja nijedno pravilo.**

Mereno je ono što vežbač dobije **posle balansiranja**, istim domenskim pravilima koja koristi aplikacija, nad svih devet
ugrađenih šablona, tri nivoa, dva cilja i četiri modela (972 trenažne nedelje, 22.896 vežbi). Granice volumena su početne,
ne naučene. Program i uputstvo za ponavljanje su u [`docs/simulations/sets_and_reps`](../simulations/sets_and_reps/Program.cs).

## Vlasnikov slučaj

Napredni, snaga, Upper/Lower četiri puta nedeljno, linearni model:

| Nedelja | Serija nedeljno | Po treningu | Izolacije |
|---|---|---|---|
| 1 | 82 | 19–22 | 2–5 serija × 10–20 |
| 2 i 3 | 104 | 25–27 | 2–6 × 10–20 |
| 4 i 5 | 120 | 28–31 | 3–6 × 9–19, pa 8–18 |

U petoj nedelji Upper A izgleda ovako: Bench Press 5 × 3–4, Barbell Row 5 × 3–4, Cable Fly 4 × 8–18, Lateral Raise 6 × 8–18,
Triceps Pushdown 4 × 8–18, Barbell Curl 6 × 8–18. To je 30 serija. Primedba je tačna: tri dana od četiri imaju 30 ili 31.

## Odakle dolazi

Dva pravila se sabiraju, a svako je za sebe razumno.

1. **Talas kroz blok važi za sve vežbe.** Linearni model u 4. i 5. nedelji dodaje seriju, pa naprednom i srednjem nivou
   propis raste sa 4 na 5, i za Bench Press i za bočno podizanje.
2. **Balansiranje dodaje još do dve**, dok mišić ne stigne do nedeljnog cilja, najviše do 6 po vežbi. Kod bočnog deltoida,
   lista i bicepsa po dve vežbe nedeljno nose ceo cilj, pa one stignu do 6.

| Linearni model | Vežbi sa 5 ili 6 serija | Od toga već u propisu | Diglo balansiranje |
|---|---|---|---|
| Početnik, snaga | 9% | 0 | 86 |
| Početnik, hipertrofija | 29% | 0 | 272 |
| Srednji, snaga | 30% | 252 | 88 |
| Srednji, hipertrofija | 47% | 314 | 220 |
| **Napredni, snaga** | **40%** | 306 | 150 |
| Napredni, hipertrofija | 71% | 344 | 397 |

Opseg 10–20 je uveden u #91, da lake bučice mogu da napreduju. Zajedno sa 6 serija daje do **120 ponavljanja jedne
izolacije** u treningu.

## Šta kaže literatura

Svaki izvor je otvoren i proveren drugi put; piše i kada je čitan samo sažetak.

**Serije**

- Rast mišića i snaga rastu sa brojem serija, ali sve sporije, i to izrazitije kod snage (Pelland i sar. 2025, 67 studija,
  sažetak).
- U jednom treningu dalje serije prestaju da daju merljivu prednost oko 11 serija po mišiću za rast, a oko 2 direktne serije
  za snagu (Remmert i sar. 2026, sažetak). Autori to ne zovu gornjom granicom.
- Obučeni muškarci sa 1, 3 ili 5 serija po vežbi: snaga se nije razlikovala, a za mišić je 5 bilo bolje od 1, dok je dokaz za 5
  prema 3 slab ili ga nema (Schoenfeld i sar. 2019, ceo tekst).
- Deset serija jedne vežbe nije bilo bolje od pet (Amirthalingam i sar. 2017, sažetak).
- **Nije nađeno:** ogled koji poredi 3 sa 5 ili 6 serija iste vežbe uz isti nedeljni volumen, ni ogled o tome koliko izolacija
  treba naprednom vežbaču u bloku snage. Ogledi na obučenima o snazi se i međusobno razilaze.

**Ponavljanja**

- Mišić raste slično sa malo i sa mnogo ponavljanja kad je serija blizu otkaza (Lopez i sar. 2021, ceo tekst; ACSM 2026). Kod
  obučenih je 20–25 dalo isto što i 8–12 (Morton i sar. 2016, ceo tekst).
- **Za poređenje 10–15 sa 15–20 nije nađen nijedan ogled**, ni preporuka da izolacije idu na 10–20.
- Procena rezerve se kvari sa dužinom serije: do 12 ponavljanja greška skoro ne raste, a preko toga raste za oko pola
  ponavljanja po svakom dodatnom (Halperin i sar. 2022, sažetak). Ova aplikacija po rezervi računa napredak, umor i volumen.
- Duge serije su neprijatnije i duže traju (tri mala ogleda sa 25–30 ponavljanja ili lakšim teretom, 7 do 12 ljudi).

Dakle: 10–20 nije „previše“ za rast, ali jeste lošije za ono po čemu se ovde upravlja, a dokaza da je bolje nema.

## Varijante

„4/5“ znači: izolacija najviše 4 serije u bloku snage i 5 u bloku hipertrofije. Glavna dizanja se ne diraju ni u jednoj.

| Varijanta | Vlasnik, serija u 1 / 3 / 5. nedelji | Najduži trening | Napredni hipertrofija, po treningu | Mišić ispod minimuma (MEV)* |
|---|---|---|---|---|
| sada (do 6) | 82 / 104 / 120 | 31 | 27,3 | 747 |
| 5/5 | 82 / 99 / 111 | 29 | 25,4 | 947 |
| **4/5** | 77 / 91 / 96 | 25 | 25,4 | 1.202 |
| 4/4 | 77 / 91 / 96 | 25 | 22,2 | 1.448 |
| 3/4 | 70 / 78 / 86 | 22 | 22,2 | 1.919 |

\* Od 12.636 parova mišić–nedelja; broje se mišići koje ta nedelja trenira.

Cena pada na mišiće koje rade samo izolacije. U vlasnikovom slučaju, sa 4 serije su ispod minimuma bočni deltoid (8 od 10),
biceps (7 do 9 od 10) i listovi (8 od 10). Ti minimumi su procena priručnika, uvećana za napredni nivo, a ne izmerena granica.
U bloku snage su uz to sporedni. U bloku hipertrofije nisu, i zato predlog tamo ostavlja 5.

**Opseg ponavljanja izolacija.** Pitanje je na kojim težinama najmanji korak na stalku staje u opseg, uz RIR 1. Gde ne staje,
težina stoji dok se ne uradi više ponavljanja od propisanih.

| Opseg | Bučica 4–20 kg | Sajla 5–40 kg | Mašina 10–80 kg | Najviše ponavljanja uz 4 / 5 serija |
|---|---|---|---|---|
| 10–20 (sada) | 7 od 9, od 8 kg | 13 od 15 | 13 od 15 | 80 / 100 |
| **8–15** | 6 od 9, od 10 kg | 12 od 15 | 12 od 15 | 60 / 75 |
| 10–15 | 4 od 9, od 14 kg | 10 od 15 | 10 od 15 | 60 / 75 |
| 8–12 | 3 od 9, od 16 kg | 9 od 15 | 9 od 15 | 48 / 60 |

8–15 čuva skoro sve što je 10–20 donelo, jer korak ne zavisi od broja ponavljanja nego od širine opsega. Usko 10–15 gubi
pola bučica.

## Predlog

1. **Izolacija najviše 4 serije u bloku snage i 5 u bloku hipertrofije.**
2. **Izolacije 8–15 umesto 10–20**, u oba bloka.

Vlasnikova peta nedelja bi pala sa 120 na 96 serija, najduži trening sa 31 na 25, a najviše ponavljanja jedne izolacije sa 120
na 60. Glavna dizanja ostaju ista.

## Šta merenje ne pokazuje

- Granice su početne. Vežbač kome su naučene granice niže već dobija manje serija.
- „Ispod minimuma“ je račun modela, a ne izmeren gubitak mišića.
- Složene vežbe u bloku hipertrofije i dalje mogu do 6 serija, pa i mrtvo dizanje. To je posebna stavka plana.
- Već napravljeni blokovi bi zadržali svoj propis (odluka iz runde 12); promena bi važila od sledećeg bloka.
