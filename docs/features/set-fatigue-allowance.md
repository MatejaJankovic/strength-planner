# Popust za broj serija

## Šta je bilo

Težina iz maksimuma je računata kao da se radi **jedna** serija: 100 kg maksimuma za 8 ponavljanja uz RIR 1 daje 76,9 kg. Četvrta
serija na toj težini počinje umorna, pa je rezerva potrošena pre kraja. Izveštaj o testiranju je to primetio na početku bloka, a
merenje je pokazalo da je u linearnom bloku najgore posle prve nedelje, jer se težina svake nedelje ponovo računa iz maksimuma.

## Šta je sada

**Za svaku seriju posle prve težina je 1% manja**, svuda gde dolazi iz maksimuma (`TrainingConstants.SetFatigueAllowance`,
`SetFatigue`): na početku bloka, kad sledeća nedelja ima drugi propis, kad uneseš nov maksimum i kad ekran
računa težinu za trening pre koga jedan nije odrađen. Za četiri serije iz primera je to 74,6 kg, dakle 72,5 na šipci.

- **Broje se propisane serije**, a ne predlog posle balansiranja. Predlog se menja posle svakog završenog treninga, a težina ne
  treba da ga prati.
- **Popust ide u oba smera.** Osam ponavljanja uz RIR 1 u četvrtoj seriji traži jačeg vežbača nego u prvoj, pa se i maksimum za
  planiranje čita tako (`E1RmCalculator.BestPlanningEstimate`). Vidi ispod zašto.
- **Isti propis sa serijom više** i dalje nosi težinu dalje, kao i do sada.
- Kod vežbe sa telesnom masom procenat ide na ukupno opterećenje.
- Gde se težina nosi iz samog treninga, popusta nema: isti propis, opseg preko 12 ponavljanja posle prve nedelje i vežba na
  vreme.

## Zašto dva broja uz jedan zapis

Prva verzija je skidala popust sa težine, a maksimum iz istih serija čitala kao da je svaka bila prva. Pregled je pokazao šta to
radi vežbaču koji upisuje baš ono što forma nudi (8 uz RIR 1 u svakoj seriji): popust se skidao u svakom bloku ponovo, i bench je sa
95 kg za godinu dana pao na 72,5. Moja simulacija to nije videla, jer njen vežbač upisuje koliko zaista može.

Zato zapis maksimuma sada nosi i vrednost za planiranje (`OneRepMaxRecord.PlanningKg`), iz iste serije ali sa njenim rednim brojem.
Prikazan maksimum, trend i rekordi ostaju na proceni najbolje serije: inače bi i jedna serija više na istoj težini bila rekord. Tri
pravila čuvaju tu vrednost:

- broje se samo ranije serije koje su bile bar isto toliko teške, pa upisano zagrevanje ne utiče;
- redni broj ne ide preko propisanog broja serija, jer balansiranje ume da doda dve, i težina bi rasla iz bloka u blok;
- ručno unet maksimum i test-serija su jedna serija, pa se čitaju kakvi jesu.

Test prolazi kroz godinu dana blokova (svi rasporedi, 1 do 6 serija, sa i bez telesne mase, sa i bez dodatih serija): ko upisuje
tačno propisano kreće svaki blok od iste težine. Obrnut raspored jednom ume da digne jedan korak, i tu stane.

## Šta važi od kada

Nov račun važi i za blok koji je u toku, čim sledeća težina bude računata. Težine koje su već upisane se ne menjaju.

## Izmereno

Prava pravila aplikacije kroz godinu dana blokova (`docs/simulations/set_fatigue`). Vežbač je model: napreduje 0,25% nedeljno,
dnevna snaga mu koleba 2%, a svaka serija ga košta 2% snage. Prvi broj je bez popusta, drugi sa njim, za 4 serije u osnovnoj
nedelji.

| Blok | Oprema | Serija do otkaza | Serija ispod dna opsega | Težina, % maksimuma |
|---|---|---|---|---|
| Hipertrofija, linearan | šipka | 59% → **31%** | 36% → 12% | 77 → 74 |
| Hipertrofija, linearan | mašina | 36% → 15% | 19% → 5% | 74 → 72 |
| Hipertrofija, linearan | bučica | 35% → 14% | 19% → 5% | 73 → 71 |
| Hipertrofija, ravan | šipka | 40% → 24% | 19% → 7% | 74 → 73 |
| Hipertrofija, obrnut | šipka | 49% → 33% | 25% → 13% | 75 → 74 |
| Snaga, linearan | šipka | 47% → 23% | 27% → 8% | 85 → 82 |

Smer je isti i kad serija košta 1% ili 3%. Koliko zaista košta zavisi od vežbe i pauze, i aplikacija to ne zna. Zato je 1%
oprezan popust, a ostatak ispravlja progresija iz odrađenih serija.

## Šta nije uvedeno

- **Ceo korak manje za 4 i više serija, samo na početku bloka** (predlog iz izveštaja). U linearnom bloku ne menja ništa, a na
  mašini i bučici skida previše: težina je tamo padala na oko dve trećine maksimuma.
- **Povećanje kad prosek serija stigne do vrha**, umesto svake. U blokovima ne menja skoro ništa.

## Cena

Prosečna težina je manja za jedan do tri procentna poena maksimuma, a prva serija ima malo više rezerve od cilja. To je i smisao:
da poslednja ima onoliko koliko je propisano.

Prvi blok posle ove izmene polazi od starih zapisa, koji nemaju vrednost za planiranje, pa ume da krene korak lakše i kad su serije
rađene po planu.

## Migracija

`AddPlanningKgToOneRepMaxRecords` dodaje kolonu koja sme da bude prazna. Stari zapisi ostaju prazni i čitaju se kao do sada.
