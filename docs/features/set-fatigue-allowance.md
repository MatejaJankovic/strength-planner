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
- **Popust ide u oba smera.** Ko težinu za četiri serije odradi po planu do poslednje, jači je nego što ta serija sama kaže, pa se
  i maksimum za planiranje čita tako (`PlanningMaximum`). Vidi ispod zašto.
- **Isti propis sa serijom više** i dalje nosi težinu dalje, kao i do sada.
- Kod vežbe sa telesnom masom procenat ide na ukupno opterećenje.
- Gde se težina nosi iz samog treninga, popusta nema: isti propis, opseg preko 12 ponavljanja posle prve nedelje i vežba na
  vreme.

## Zašto dva broja uz jedan zapis

Prva verzija je skidala popust sa težine, a maksimum iz istih serija čitala kao da je svaka bila prva. Pregled je pokazao šta to
radi vežbaču koji upisuje baš ono što forma nudi (8 uz RIR 1 u svakoj seriji): popust se skidao u svakom bloku ponovo, i bench je sa
95 kg za godinu dana pao na 72,5. Moja simulacija to nije videla, jer njen vežbač upisuje koliko zaista može.

Zato zapis maksimuma sada nosi i vrednost za planiranje (`OneRepMaxRecord.PlanningKg`). Prikazan maksimum, trend i rekordi ostaju na
proceni najbolje serije: inače bi ista serija bila rekord čim nedelja propiše seriju više.

Druga verzija je seriju čitala po njenom rednom broju, najviše do propisanog. Drugi pregled je našao dva kvara iste vrste:

- ko uradi seriju ili dve manje, a i samo balansiranje ume to da zatraži, opet je iz bloka u blok padao;
- obrnut blok istu težinu nosi kroz nedelje sa sve više serija, pa je maksimum rastao a da ništa nije zarađeno.

Treći pregled je našao još dva:

- plan koji smenjuje hipertrofiju i snagu je padao, na mašini sa korakom od 5 kg i za desetinu posle dve godine. Težina se zaokružuje
  naniže, a taj gubitak se upisivao u maksimum i u sledećem bloku ponovo zaokruživao. To je bilo i pre popusta, samo manje;
- izolacija ličnog šablona preko 12 ponavljanja je rasla, jer se tamo težina prenosi iz nedelje u nedelju bez maksimuma.

Svi su nestali kad je čitanje postalo tačno obrnuto od računanja težine:

- **poslednja serija na nekoj težini čita se kao poslednja od onih za koje je težina računata**, bez obzira na to koliko ih je bilo.
  Ranije serije se čitaju po svom rednom broju;
- **broj serija za koje je težina računata** je onaj iz prve nedelje od koje se ta težina nosi (`SetFatigue.SetsBehindTheLoad`),
  a ne iz tekuće;
- **trening odrađen po planu ne spušta maksimum iz koga je težina računata** (`PlanningMaximum`). Lakša težina od ponuđene iz tog
  maksimuma, ponavljanje manje ili manja rezerva su podatak, i tada važi procena iz serija. Važi i u treninzima posle toga, dok
  je takav trening među onima iz kojih se maksimum bira;
- lakše serije, pre ili posle glavne, ne utiču na nju;
- ručno unet maksimum i test-serija su jedna serija, pa se čitaju kakvi jesu.

Da noviji slabiji trening ukida to zadržavanje, tražio je četvrti pregled. Bez toga su lake nedelje svakog bloka iznova
potvrđivale maksimum koji je unet previsoko ili koji snaga više ne prati, a teške nedelje su ostajale preteške i u trećoj godini.
Sa tim nijedan od 2.850 simuliranih vežbača u trećoj godini nema osetno više serija ispod dna opsega nego pre popusta (granica je 15
procentnih poena): ni sa maksimumom unetim 10 ili 25% previsoko, ni kad snaga pada 1% nedeljno.

Ekran „Poznati maksimumi“ zato od više zapisa sa istom vrednošću za planiranje pokazuje onaj sa najvećom procenom: trening po planu
ne sme da spusti uneti maksimum na ekranu.

Test prolazi kroz tri godine blokova: jedan cilj ili više njih naizmenično, svi rasporedi, 1 do 6 serija, vežba na jednom ili dva
dana, koraci od 1 do 5 kg, sa i bez telesne mase, i šest načina rada (po planu, serija ili dve manje, dve više, lakše serije pre
ili posle glavne). Ko potvrdi brojeve iz forme kreće svaki blok od iste težine.

Ostaju tri ograničenja:

- obrisana pa ponovo upisana prva serija dobija redni broj na kraju, pa se čita kao poslednja. To ume da digne maksimum za
  planiranje za nekoliko procenata, dok sledeći trening to ne ispravi. Izmena serije na mestu nema taj efekat;
- kad je ista vežba na dva dana sa vrlo različitim brojem serija (8 i 3), a na dužem radiš jednu tešku pa lakše serije, kraći dan ume
  da dobije do 5% više, dok ga upisana rezerva ne spusti;
- izolacija ličnog šablona preko 12 ponavljanja se zaokružuje na najbliži korak, pa ume da ode koji korak naviše, kao i bez
  popusta. Retko, u obrnutom rasporedu na mašini, ide naniže.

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

Prosečna težina je manja za jedan do tri procentna poena maksimuma kod tri i četiri serije, a kod šest do pet. Prva serija ima malo više rezerve od cilja. To je i smisao:
da poslednja ima onoliko koliko je propisano.

Prvi blok posle ove izmene polazi od starih zapisa, koji nemaju vrednost za planiranje, pa ume da krene korak lakše i kad su serije
rađene po planu.

## Migracija

`AddPlanningKgToOneRepMaxRecords` dodaje kolonu koja sme da bude prazna. Stari zapisi ostaju prazni i čitaju se kao do sada.
