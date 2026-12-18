# Poruke za naziv nove vežbe (G9)

Izveštaj o testiranju, G9: pri dodavanju sopstvene vežbe tri razloga odbijanja naziva davala su poruke koje
nijedan nisu imenovale.

| Unos | Ranije | Sada |
| --- | --- | --- |
| Naziv koji već postoji (`bench press`) | „Radnja nije moguća u trenutnom stanju. Osveži ekran i pokušaj ponovo.“ | „Vežba „Bench Press“ već postoji u katalogu.“ |
| Naziv od samih razmaka | „The Name field is required.“ (prošao je proveru na ekranu, a server ga je skratio na ništa) | „Unesi naziv vežbe.“ |
| Prazan naziv | „Unesi naziv vežbe.“ (već je bilo dobro) | „Unesi naziv vežbe.“ |
| Naziv duži od 128 znakova | „Unesi naziv vežbe.“ | „Naziv može da ima najviše 128 znakova, a ovaj ima 142.“ |

## Kako

- **Provera je na ekranu, pre slanja** (`features/exercises/exercise-name.ts`, `exerciseNameProblem`). Ekran
  već ima ceo katalog koji server pregleda: ugrađene vežbe i lifterove sopstvene. Naziv je zauzet ako ga neka
  od njih nosi, bez obzira na velika i mala slova, što je i pravilo servera. Poruka navodi vežbu kako je
  zapisana u katalogu.
- **Dužina se meri bez razmaka na krajevima**, jer server dobija skraćen naziv.
- Server se nije menjao. Na ovom zahtevu 409 znači samo zauzet naziv, a produkcija ne šalje opis greške,
  pa se razlog čita iz statusa, ne iz teksta (runda 20).

## Šta je provera uživo dodala

Dve stvari je našao tek telefon, a ne testovi:

1. **Poruka se nije videla.** Na 375 px je polje za naziv iznad ekrana kad se pritisne „Dodaj vežbu“.
   Poruka bi se pojavila tamo gde je niko ne vidi, pa bi izgledalo da dugme ne radi. Odbijen naziv sada
   dobija fokus, i polje sa porukom dolazi na ekran.
2. **409 od servera** (vežbu je u međuvremenu dodao drugi tab ili uređaj) prvo je išao u poruku iznad forme,
   koja je takođe van ekrana. Sada se spisak učita ponovo (`ExerciseService.refresh()`). Vežba se pojavi u
   katalogu, polje kaže koja vežba nosi naziv i dobija fokus. Ako ni novi spisak ne objasni odbijanje (nema
   mreže, ili baza poredi velika i mala slova drugačije od pregledača), poruka iznad forme kaže „Vežba sa tim
   nazivom već postoji. Izaberi drugi naziv.“, a polje opet dobija fokus.

Pregled je dodao još jedno: fokus je dolazio pre nego što je poruka iscrtana, pa bi čitač ekrana pročitao
polje bez nje. Fokus sada čeka iscrtavanje (`afterNextRender`), a poruka ima `role="alert"`. Pregled je
takođe ispravio tabelu iznad: ova beleška je prvo tvrdila da je i potpuno prazan naziv dobijao englesku
poruku, a nije.

## Provera

- Server 2326 (bez izmena), klijent 755 → 767 (posle spajanja sa #178); `npm run build` prolazi.
- **Revert merenja:**

  | Vraćeno | Pada |
  | --- | --- |
  | Stari ekran (komponenta sa `main`) | 7 od 21 |
  | Bez fokusa na odbijen naziv | 2 |
  | Fokus pre iscrtavanja poruke | 1 |
  | 409 bez ponovnog učitavanja spiska | 3 |
  | Posle ponovnog učitavanja bez poruke kad naziva nema | 1 |

- Jedan postojeći test je dodavao „Hack Squat“, koji već stoji u spisku istog testa. Nova provera ga s
  pravom odbija, pa test sada dodaje „Leg Press“.
- **Uživo** (lokalni API i web, test nalog, 375 px):
  - `bench press` → poruka „Vežba „Bench Press“ već postoji u katalogu.“, bez zahteva serveru;
  - naziv od 142 znaka → poruka sa granicom i dužinom, polje u fokusu i na ekranu;
  - naziv dodat preko API-ja posle učitavanja ekrana → 409, spisak se osvežio (43 → 44 vežbe), polje
    kaže koja vežba nosi naziv. Na test nalogu su ostale dve probne vežbe; brisanje sopstvene vežbe još ne
    postoji (to je korak 5 plana).
