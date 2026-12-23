# Vežbe na vreme

Plank je bio u katalogu kao izolacija: 10–20 „ponavljanja“ sa RIR-om. Broj koji bi neko tu upisao nije značio ništa, a
ulazio je u procenu maksimuma, u ocenu umora i u granice volumena.

## Šta je novo

Vežba sada može da bude tipa **„Na vreme“** (`ExerciseType.Timed`), pored složene i izolacione. Plank iz kataloga je
prvi takav, a tip može da se izabere i za sopstvenu vežbu (nošenje, vis na vratilu).

- **Unos je u sekundama** (1–600), sa korakom od 5. Nema RIR-a ni otkaza. Težina je dodatno opterećenje i sme da bude 0.
- **Propis je trajanje**, podrazumevano 30–60 s za svaki cilj, a u ličnom šablonu od 5 do 600 s po izboru.
- **Serije vode isto pravilo kao i sve ostalo:** osnova po nivou, talas periodizacije, polovina u deload-u i
  prilagođavanje nedeljnom volumenu. Trajanje se kroz blok ne pomera.
- **Težinu ne predlaže niko.** Sledeći trening istog dana dobija najveću težinu koja je danas držana, bez koraka i bez
  popusta u deload-u. Ekran kaže kako se napreduje: kad sve serije stignu do gornje granice, dodaj opterećenje ili
  izaberi težu varijantu.

## Gde sekunde ne ulaze

| Mesto | Šta se dešava |
|---|---|
| Procena maksimuma, rekordi, e1RM trend, „Poznati maksimumi“ | vežbe na vreme tu nema; ni maksimum joj se ne unosi |
| Ocena umora | serije na vreme se ne broje ni u rezervu, ni u otkaz, ni u pad snage, ni u volumen naspram MRV-a |
| Granice volumena | nedelja broji seriju kao celu, ali iz nje se ne čita ni snaga ni napor, pa mišić koji treniraju samo takve vežbe ne pomera granice |
| Tonaža | 0, jer nema ponavljanja kojima bi se težina pomnožila |
| Nedeljni volumen | **ulazi**, cela serija po udelu mišića |

Najvažniji test je zato „blizanac“: isti blok jednom bez vežbe na vreme i jednom sa njom, i zahtev da se
**ništa** što ponavljanja odlučuju ne promeni. Uz njega stoji kontrola: ista vežba upisana u ponavljanjima mora to da
promeni, inače bi test prolazio i kad ništa ne meri.

## Zašto jedinicu određuje plan, a ne tip vežbe

Trening koji je počeo pre nadogradnje ima plank propisan u ponavljanjima i serije upisane tako. Kad bi jedinicu
određivao tip, takav trening ne bi mogao da se završi. Zato red plana nosi `SecondsMin/SecondsMax`, i server prima
seriju u onoj jedinici koju njen red propisuje; ostale odbija. Ista mešavina je zabranjena i u bazi, sa tri ograničenja:
red je ili u ponavljanjima ili u sekundama, nikad oboje i nikad nijedno.

Tip odlučuje o svemu ostalom: vežba na vreme se ne procenjuje ni kad njen stari red nosi ponavljanja.

## Migracija `AddTimedExercises`

- Dodaje kolone za sekunde i tri ograničenja.
- Plank postaje „na vreme“, a njegovi redovi u treninzima **koji nisu počeli** i u ličnim šablonima dobijaju 30–60 s.
  Predložena težina se u njima briše, jer je bila izvedena iz ponavljanja.
- Odrađeni, započeti i preskočeni treninzi ostaju kakvi jesu.
- Maksimumi koje je neko upisao za plank se **ne brišu**, nego se samo više ne pokazuju i ne koriste.
- Povratak unazad se odbija ako postoji ijedna serija u sekundama, jer bi je izgubio.

Pokrenuta je prvo na kopiji razvojne baze, u oba smera, uz poređenje svih ostalih podataka, pa tek onda na razvojnoj.

## Odluke koje nisu izmerene

- **30–60 s je procena, ne nalaz.** Nema istraživanja koje bi trajanje izdržaja vezalo za MEV ili MAV, pa je broj isti za
  sve ciljeve i menja se u šablonu.
- **Serija na vreme broji se kao jedna cela serija volumena.** Isto toliko je plank brojao i do sada.
- **Nema predloga trajanja ni težine.** Pravilo progresije stoji na Epley formuli, a ona za izdržaj ne govori ništa.
- **Nošenje nije dodato u katalog**, jer bi traženje mišića za njega bila nova odluka o modelu.

## Merenja

- Vraćeno je po jedno staro pravilo na serveru, 25 puta. U 24 slučaja pada bar jedan test. Jedino uklanjanje uslova da se
  cilj po seriji ne računa za sekunde ne obara ništa: za opseg nula ta računica ionako ne vraća cilj, pa uslov stoji
  samo kao jasna namera.
- Na klijentu je isto urađeno za 29 pravila; ishod je dopunjen posle pregleda.
- Uživo na 390 px: sopstvena vežba „na vreme“, šablon sa njom i plankom, plan od tog šablona, upis, ispravka i završetak.
  Linearni blok nosi 4, 5, 5, 6, 6 i 2 serije planka, svake nedelje 30–60 s; nošenje sa 24 kg je sledeće nedelje opet 24
  kg, i vežbe na vreme nema u „Unesi maksimume“ ni u meniju e1RM trenda. Istorija broji 8 serija i samo tonažu čučnja (480
  kg).

## Ograničenja

- Sopstvena vežba koja je već u planu ili šablonu ne može da pređe na vreme: tip se tada ne menja. Arhiviraj je i napravi
  novu.
- Zamena „samo za ovaj trening“ radi između vežbi istog tipa, pa se plank menja samo drugom vežbom na vreme.
- Nema štoperice u unosu; pauza između serija radi kao i do sada.
