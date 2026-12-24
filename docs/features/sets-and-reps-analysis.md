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
2. **Balansiranje dodaje još do dve**, dok mišić ne stigne do nedeljnog cilja, najviše do 6 po vežbi. Kod bočnog deltoida i
   lista po dve vežbe nedeljno nose skoro ceo cilj, a biceps ima jednu izolaciju uz polovičan doprinos veslanja i zgibova,
   pa te vežbe stignu do 6.

| Linearni model | Vežbi sa 5 ili 6 serija | Od toga već u propisu | Diglo balansiranje |
|---|---|---|---|
| Početnik, snaga | 9% | 0 | 86 |
| Početnik, hipertrofija | 29% | 0 | 272 |
| Srednji, snaga | 30% | 252 | 88 |
| Srednji, hipertrofija | 47% | 314 | 220 |
| **Napredni, snaga** | **40%** | 306 | 150 |
| Napredni, hipertrofija | 71% | 344 | 397 |

Opseg 10–20 je uveden u #91 iz dva razloga: priručnik (str. 10–11) kaže da se viši opseg obično koristi za izolacije, i lake
bučice su mogle da napreduju. Zajedno sa 6 serija daje do **120 ponavljanja jedne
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
  treba naprednom vežbaču u bloku snage. Ogledi na obučenima o snazi se i međusobno razilaze: u dva je više serija za noge dalo
  više snage (Enes i sar. 2023; Brigatto i sar. 2022, sažeci).

**Ponavljanja**

- Mišić raste slično sa malo i sa mnogo ponavljanja kad serije idu do otkaza (Lopez i sar. 2021, ceo tekst; netrenirani i
  rekreativci, bez vrhunski treniranih). ACSM 2026 (ceo tekst) za rast smatra dovoljnim i 2–3 ponavljanja u rezervi. Kod obučenih je
  20–25 dalo isto što i 8–12 (Morton i sar. 2016, ceo tekst).
- **Za poređenje 10–15 sa 15–20 nije nađen nijedan ogled**, ni preporuka sa brojevima baš za izolacije. Za viši opseg govore
  priručnik i primer u stavu IUSCA 2021, oba bez ogleda koji to poredi.
- Procena rezerve se verovatno kvari sa dužinom serije: do 12 ponavljanja greška skoro ne raste, a preko toga raste za oko
  pola ponavljanja po svakom dodatnom (Halperin i sar. 2022, sažetak). Nalazi nisu jednoznačni: u čučnju greška kod
  prijavljenog RIR 1 nije rasla sa dužinom serije (Zourdos i sar. 2021, sažetak), a za izolacije preko 12 ponavljanja nije
  nađeno nijedno merenje.
- Duge serije su neprijatnije (tri mala ogleda sa 25–30 ponavljanja ili lakšim teretom, 7 do 12 ljudi, sažeci), a da duže
  traju mereno je samo u jednom od njih (7 ljudi).

Dakle: nije nađeno da je 10–20 „previše“ za rast, ni da je bolje. Verovatno je lošije za procenu rezerve, po kojoj aplikacija
računa napredak, umor i volumen, ali to za izolacije nije mereno, a i 8–15 prelazi 12.

## Varijante

„4/5“ znači: izolacija najviše 4 serije u bloku snage i 5 u bloku hipertrofije. „Bez talasa“ znači da u bloku snage samo
glavna dizanja dobijaju seriju više u 4. i 5. nedelji.

| Varijanta | Vlasnik, serija u 1 / 3 / 5. nedelji | Najduži trening | Napredni hipertrofija, po treningu | Mišić ispod minimuma (MEV)* |
|---|---|---|---|---|
| sada (do 6) | 82 / 104 / 120 | 31 | 27,3 | 747 (7,6%) |
| 5/5 | 82 / 99 / 111 | 29 | 25,4 | 947 (9,6%) |
| 5/5 bez talasa | 82 / 99 / 105 | 27 | 25,4 | 958 (9,7%) |
| **4/5** | 77 / 91 / 96 | 25 | 25,4 | 1.202 (12,2%) |
| 4/4 | 77 / 91 / 96 | 25 | 22,2 | 1.448 (14,7%) |
| 3/4 | 70 / 78 / 86 | 22 | 22,2 | 1.919 (19,4%) |

\* Od 9.882 para mišić–nedelja: mišići koje ta nedelja trenira i čiji je minimum veći od nule.

**Cena** nije ista u dva cilja:

- **Blok snage, izolacija do 4:** 773 para ispod minimuma umesto 434. Najviše gube bočni deltoid (+102), listovi (+60),
  biceps (+36) i kvadriceps (+36), pa latovi (+32). Kod vlasnika su ispod minimuma bočni deltoid (8 od 10), listovi (8 od 10)
  i biceps (7 do 9 od 10; u prvoj nedelji je i sada ispod). U bloku snage su ti mišići sporedni.
- **Blok hipertrofije, izolacija do 5:** 429 umesto 313. Tu najviše gube mišići koje rade i složene vežbe: grudi (+45),
  gornja leđa (+34) i latovi (+14), a isto toliko i trbuh (+14); bočni deltoid ništa. Sa 4 bi bilo 675, i zato predlog tamo ostavlja 5.

Ti minimumi su procena priručnika, uvećana za napredni nivo, a ne izmerena granica.

**Šta se dešava sa složenim vežbama.** Nijedno glavno dizanje u bloku snage ne prelazi svoj propis; uz 4/5 se 73 od 4.086 vraća
na njega, a 3 gube seriju. Ostale složene vežbe nemaju tu zaštitu, pa balansiranje deo skinutog posla vraća njima: sa 6
serija ih je 978 umesto 889 od 3.906. Vlasnikova glavna dizanja se ne menjaju.

**Opseg ponavljanja izolacija.** Pitanje je na kojim težinama najmanji korak na stalku staje u opseg, uz RIR 1. Gde ne staje,
težina stoji dok se ne uradi više ponavljanja od propisanih.

| Opseg | Bučica 4–20 kg | Sajla 5–40 kg | Mašina 10–80 kg | Najviše ponavljanja uz 4 / 5 serija |
|---|---|---|---|---|
| 10–20 (sada) | 7 od 9, od 8 kg | 13 od 15 | 13 od 15 | 80 / 100 |
| **8–15** | 6 od 9, od 10 kg | 12 od 15 | 12 od 15 | 60 / 75 |
| 10–15 | 4 od 9, od 14 kg | 10 od 15 | 10 od 15 | 60 / 75 |
| 8–12 | 3 od 9, od 16 kg | 9 od 15 | 9 od 15 | 48 / 60 |

8–15 u punom opsegu čuva skoro sve što je 10–20 donelo, jer je širok u odnosu na svoje dno. Usko 10–15 gubi pola bučica.

Talas pomera i opseg. U linearnom bloku su četvrta i peta nedelja sada 9–19 i 8–18. Sa 8–15 bi bile 7–14 i 6–13, a sa 8–12
su 7–11 i 6–10. Kad se dno zadrži na 8, opseg se suzi, pa korak u petoj nedelji (8–13) staje samo na 4 od 9 bučica, isto kao
kod 10–15.

Svaki od ovih izbora menja raniju odluku (#91) da izolacija kreće od 10, jer je bočno podizanje na osam ponavljanja već teško
za zglob.

## Predlog

1. **Izolacija najviše 4 serije u bloku snage i 5 u bloku hipertrofije.**
2. Izolacije 8–15 umesto 10–20, u oba bloka.

Blaži izbor za serije je „5/5 bez talasa“: 105 serija i trening do 27, uz skoro istu cenu kao samo 5/5.

## Odluka vlasnika (24. decembar 2026)

1. **Izolacija najviše 4 serije u bloku snage i 5 u bloku hipertrofije**, kao u predlogu.
2. **Izolacije 8–12**, a ne predloženih 8–15.

Vlasnikova peta nedelja time pada sa 120 na 96 serija, najduži trening sa 31 na 25, a najviše ponavljanja jedne izolacije sa
108 na 40 (u drugoj i trećoj nedelji sa 120 na 48).

Cena opsega 8–12 je poznata i prihvaćena: korak od 2 kg staje u opseg tek od bučice od 16 kg. Ispod toga aplikacija i dalje radi
ono što je uvedeno u #85: cilj ponavljanja na kartici ide preko 12 dok korak ne bude zarađen, pa laka bučica ne skače na
težinu koju vežbač ne može da izvede. Zauzvrat se iz svake takve serije do 12 ponavljanja ponovo čita procena maksimuma.

Pravila su promenjena u [Izolacije: manje serija i ponavljanja](isolation-sets-and-reps.md) (#200).

## Šta merenje ne pokazuje

- Granice su početne. Vežbač kome su naučene granice niže već dobija manje serija.
- „Ispod minimuma“ je račun modela, a ne izmeren gubitak mišića.
- Složene vežbe u bloku hipertrofije i dalje mogu do 6 serija, pa i mrtvo dizanje. To je posebna stavka plana.
- Već napravljen blok zadržava propis i opseg ponavljanja (odluka iz runde 12), ali se predlog serija računa ponovo posle svakog
  završenog treninga. Da nova granica važi tek od sledećeg bloka, mora da se upiše uz blok.
