# Dve složene vežbe za naprednog i granica za mrtvo dizanje

## Šta je bilo

Napredni je van bloka snage dobijao **jednu** složenu vežbu po treningu i pet izolacija, po priručnikovom „do 3 složene vežbe
nedeljno, pretežno izolacije". Na Upper/Lower to su bili benč i zgib: nijednog veslanja, a gornja leđa ispod minimuma (MEV) u
svakoj nedelji hipertrofije. Izveštaj o testiranju je našao i drugu stranu istog problema: jedino preostalo mrtvo dizanje je
balansiranje podiglo sa 4 na 6 serija, 8–12 uz jednu u rezervi.

## Šta je sada

- **Napredni ima dve složene vežbe po treningu u svakom bloku**, isto koliko i srednji nivo. U bloku snage je to već imao.
- **Mrtvo dizanje ima najviše 4 serije** (`Exercise.MaxSets`, iz kataloga), osim kad je glavno dizanje bloka snage. Na 8–12 iz
  ličnog šablona je i tamo pomoćni rad, pa granica ostaje. Važi i za talas bloka i za balansiranje, a upisuje se na plan kao i
  granica izolacije, pa blok u toku ostaje kakav jeste.
- Broj koji je vežbač sam upisao u šablon stoji i kad je veći.
- Pri zameni do kraja bloka granica ide sa vežbom: mrtvo dizanje je donosi na novo mesto, i za propis nedelje, a kad ode, ode i
  ona. Propis se pri vraćanju ne diže nazad. Zamena samo za jedan trening ne menja broj serija, pa granica tu ne važi.

Cilj više ne utiče na to **koje** vežbe ulaze u trening, samo na redosled. Zato `MaxCompoundsPerSession` i `ForLevel` više ne
primaju cilj.

## Izmereno

Napredni, hipertrofija, sve trenažne nedelje ugrađenih šablona, posle balansiranja. Broje se parovi nedelja i mišić, a prve
dve kolone se ne preklapaju, pa je ukupan manjak 418 → 224:

| | Radi se, a ispod MEV-a | Bez ijedne serije | Serija po treningu, prosek | Najviše |
|---|---|---|---|---|
| Jedna složena vežba | 292 | 126 | 25,2 | 31 |
| Dve složene vežbe | **116** | **108** | 26,5 | 32 |
| Dve, mrtvo dizanje do 4 | **116** | 108 | 26,5 | 32 |
| Dve, mrtvo dizanje do 3 | 138 | 108 | 26,5 | 32 |

Preostalih 108 su samo listovi i trbuh na Full Body šablonima. Na Upper/Lower (4 dana i x3) napredni u hipertrofiji sada ima MEV
za svaki mišić u svakoj nedelji. Nijedna nedelja ne prelazi MRV.

Granica od 3 bi ostavila zadnju ložu ispod minimuma u još 18 nedelja, a ni za srednji nivo nije besplatna (62 umesto 58). Zato 4.

## Cena

- Trening je u proseku duži za oko jednu seriju, a složene serije zamaraju više od izolacija.
- Uz dve složene ostaju četiri izolacije umesto pet, pa napredni u hipertrofiji gubi listove na Full Body (2 dana), a listove i
  trbuh na Full Body (4 dana). Na onom od tri dana ih ni do sada nije imao, kao ni srednji nivo ni na jednom.
- Srednji i napredni sada imaju isti sastav treninga. Razlikuju ih granice volumena, prag za deload i opterećenje.

## Provera

Zabeleženi spiskovi u testovima su se smanjili: četiri izuzetka „napredni nema nijednu vežbu za jednu glavu leđa" su nestala, a
sa njima i ceo spisak `AdvancedPullingGaps`.

## Migracija

`AddMaxSetsToExercises` dodaje kolonu koja sme da bude prazna. Vrednost za mrtvo dizanje upisuje poravnanje kataloga pri
sledećem pokretanju aplikacije.
