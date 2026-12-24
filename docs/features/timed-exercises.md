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
  popusta u deload-u. Posle deload-a se vraća težina koja je u njemu bila u planu, jer je lakši izdržaj tada odmor.
- **Težina se ne gubi.** Ako je sledeća nedelja preskočena, ili je vežba u njoj bila zamenjena samo za taj trening,
  težina se pri otvaranju kasnijeg treninga čita iz poslednje ranije nedelje istog dana koja je ima. Ono što je držano u
  deload-u bez planirane težine koristi se samo kad druge nema.
- **Ekran kaže kako se napreduje:** kad sve serije stignu do gornje granice, dodaj opterećenje ili izaberi težu
  varijantu. U deload-u i u bloku održavanja tog saveta nema, jer tada ne treba tražiti više.

## Gde sekunde ne ulaze

| Mesto | Šta se dešava |
|---|---|
| Procena maksimuma, rekordi, e1RM trend, „Poznati maksimumi“ | vežbe na vreme tu nema; ni maksimum joj se ne unosi |
| Ocena umora | serije na vreme se ne broje ni u rezervu, ni u otkaz, ni u pad snage, ni u volumen naspram MRV-a |
| Granice volumena | **delimično**: iz serije se ne čita ni snaga ni napor, ali se broji u volumen na kome se nedelja ocenjuje (vidi ispod) |
| Tonaža | 0, jer nema ponavljanja kojima bi se težina pomnožila |
| Nedeljni volumen | **ulazi**, cela serija po udelu mišića |

Najvažniji test je zato „blizanac“: isti blok jednom bez vežbe na vreme i jednom sa njom, i zahtev da se
**ništa** što ponavljanja odlučuju ne promeni: ni predlozi, ni ocena umora, ni deload, ni ono što granice čitaju o naporu
i snazi. Uz njega stoji kontrola: iste te serije na izolaciji **moraju** da promene ocenu umora i udeo otkaza, inače bi test prolazio i
kad ništa ne meri. Prva verzija ove beleške je tvrdila da kontrola postoji, a nije je bilo; našao ju je pregled.

### Granice volumena broje izdržaje

Ako isti mišić rade i plank i vežba sa ponavljanjima, izdržaji ulaze u broj serija na kome se ta nedelja ocenjuje. Primer
iz testa: četiri serije čučnja nedeljno su ispod cilja od pet i cilj se ne pomera. Uz četiri izdržaja za isti mišić
nedelja je iznad cilja, pa isti čučanj bez napretka kaže da cilj nije bio dovoljan, i cilj ide na šest.

Tako je ostavljeno namerno. Prilagođavanje serija takođe broji izdržaje, pa bi oduzimanje na jednom mestu značilo da se
nedelja planira po jednom broju, a ocenjuje po drugom. Mišić koji treniraju samo izdržaji ne pomera granice, jer o njemu
nema nijednog čitanja snage ni napora.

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
- Na klijentu je isto urađeno za 29 pravila. U prvom krugu četiri nisu obarala nijedan test (napomena o koraku, „Na vreme“ u
  izboru tipa, tekst zamene i natpis „Dodatno opterećenje“), a jedna izmena se nije ni prevela. Dopisani su testovi, pa
  sada svako od njih obara bar jedan.
- Posle dva pregleda isto je mereno za dvanaest pravila na serveru i jedno na klijentu: svako obara bar jedan
  test. Četiri prvo nisu obarala ništa (samo isti dan, samo isti blok, deload pri čitanju i serije upisane u
  ponavljanjima), pa su testovi za njih dopisani ili pooštreni.
- Uživo na 390 px: sopstvena vežba „na vreme“, šablon sa njom i plankom, plan od tog šablona, upis, ispravka i završetak.
  Linearni blok nosi 4, 5, 5, 6, 6 i 2 serije planka, svake nedelje 30–60 s; nošenje sa 24 kg je sledeće nedelje opet 24
  kg, i vežbe na vreme nema u „Unesi maksimume“ ni u meniju e1RM trenda. Istorija broji 8 serija i samo tonažu čučnja (480
  kg). Kad je druga nedelja preskočena, treća i dalje ima 24 kg, a u bloku održavanja saveta za napredak nema.

## Ograničenja

- Sopstvena vežba koja je već u planu ili šablonu ne može da pređe na vreme: tip se tada ne menja. Arhiviraj je i napravi
  novu.
- Zamena „samo za ovaj trening“ radi između vežbi istog tipa, pa se plank menja samo drugom vežbom na vreme.
- Nema štoperice u unosu; pauza između serija radi kao i do sada.
