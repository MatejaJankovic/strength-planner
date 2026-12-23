# Čarobnjak za plan: od broja dana do prvog treninga

Iz izveštaja o testiranju (korak 5). Čarobnjak je uvek nudio prvi šablon sa spiska, Full Body za dva dana, uz upozorenje da
je rast mali. Bez naziva je dugme bilo ugašeno, a nije pisalo zašto. „Napravi plan od šablona“ je samo otvaralo ekran Plan.
Posle pravljenja plana nije bilo sledećeg koraka, iako je uputstvo tvrdilo da aplikacija vodi na „Trening“.

## Šta je novo

- **Prvo pitanje je „Koliko dana nedeljno treniraš?“** Ponuđeni su samo dani za koje postoji šablon (ugrađeni od 2 do 6, i
  dani tvojih šablona). Dok odgovora nema, ostatak forme se ne vidi.
- **Pitanje je unapred odgovoreno kad je odgovor poznat:** došao si sa svog šablona, ili već imaš plan, pa se nudi šablon iz
  njegovog poslednjeg bloka. Odgovor se može promeniti, i tada menja šablon u svim blokovima.
- **Naziv se predlaže iz šablona** prvog bloka i prati ga dok ga sam ne otkucaš. Prazan naziv kaže „Upiši naziv plana.“
- **Posle pravljenja** stoji koji je prvi trening i dugme „Počni prvi trening“. Ako vežbama fali maksimum, piše koliko ih
  je, uz dugme za unos.
- **„Napravi plan“ je na svakom tvom šablonu** i otvara čarobnjak sa njim, umesto jednog dugmeta na dnu strane.
- Uvodna kartica („Još nemaš dugoročni plan“) se sklanja dok je čarobnjak otvoren. Ranije su na ekranu stajala dva dugmeta
  „Napravi plan“.

- **Posle unosa maksimuma dugme vodi na „Trening“**, kad se došlo pred trening: sa novog plana ili sa napomene na
  „Trening“. Ranije je uvek vodilo na Plan.

Upozorenje da nov plan gasi stari pojavljuje se samo dok stari nije završen. To je urađeno ranije, u #187.

## Koji šablon za koliko dana

Predlaže se prvi ugrađen šablon sa toliko dana, osim kad se krenulo od poznatog šablona (svog, ili iz poslednjeg bloka):
on ima prednost za svoj broj dana. Redosled u katalogu tako od sada nešto odlučuje, pa ga drži test. Izmereno je
u koliko parova nedelja-mišić predlog **posle balansiranja** ostaje ispod MEV-a, u pet trenažnih nedelja linearnog bloka
(13 mišića, dakle 65 parova). Parovi su snaga / hipertrofija:

| Dana | Šablon | Početnik | Srednji | Napredni |
|---|---|---|---|---|
| 2 | **Full Body (2 dana)** | 30 / 19 | 22 / 21 | 30 / 32 |
| 3 | **Full Body** | 14 / 10 | 13 / 10 | 15 / 19 |
| 3 | Push/Pull/Legs | 14 / 10 | 5 / 1 | 20 / 20 |
| 4 | **Upper/Lower** | 13 / 8 | 0 / 0 | 1 / 1 |
| 4 | Full Body (4 dana) | 15 / 11 | 10 / 10 | 11 / 6 |
| 5 | **Upper/Lower + Push/Pull/Legs** | 5 / 5 | 0 / 0 | 0 / 5 |
| 5 | Legs Specialization | 0 / 0 | 0 / 0 | 0 / 5 |
| 6 | **Push/Pull/Legs x2** | 5 / 5 | 0 / 0 | 0 / 1 |
| 6 | Upper/Lower x3 | 0 / 0 | 0 / 0 | 0 / 1 |

- **Tri dana:** na Full Body 10 parova su trbuh i listovi, koje taj šablon svesno ne radi. Bez ta dva mišića, na oba
  šablona, početnik ima 4 / 0 na oba, srednji 3 / 0 naspram 4 / 0, a napredni 5 / 9 naspram 15 / 20. Uz to Full Body u
  baznoj nedelji 9 do 10 od preostalih 11 mišića radi bar dvaput nedeljno, a Push/Pull/Legs 1 do 2. Kome su trbuh i listovi
  važni, srednjem nivou Push/Pull/Legs daje i njih.
- **Pet dana:** Legs Specialization ima bolji broj, ali je specijalizacija za noge, a ne opšti predlog.
- **Šest dana:** Upper/Lower x3 je početniku bolji za pet parova, ali nosi upozorenje o šest dana koje tek treba izdržati, i
  sam upućuje na Push/Pull/Legs x2.

Predlog je isti za svaki nivo. Drugi šablon se bira u bloku.

## Šta je pregled našao

- Kad spisak šablona dvaput zaredom ne stigne, čarobnjak je ostajao prazan: rezervni spisak iz prvog pokušaja je
  računat kao pravi.
- „Unesi maksimume“ na novom planu je vodilo na ekran sa kog se vraćalo na Plan, bez dugmeta za prvi trening.
- Izabran dan se nije bojio dok ne stigne predlog, a čitaču ekrana ništa nije reklo da je šablon izabran.
- Vežbač koji je krenuo od svog šablona ga je gubio čim proba drugi broj dana, i povratak na isti broj ga nije vraćao.
- Kasni spisak iz ranijeg otvaranja je mogao da popuni novo.
- Potvrda brisanja otvorena za stari plan je posle pravljenja stajala uz nov, i obrisala bi njega (starija greška).
- „Napravi plan“ na praznom ekranu „Trening“ je i dalje samo otvaralo ekran Plan.
- Povratak na svoj šablon nije vraćao i izbor „Prati moj šablon“, a pri drugom otvaranju taj šablon nije imao prednost
  dok nov spisak ne stigne.
- Greška neuspelog brisanja starog plana je ostajala uz nov (starija greška).
- Prva verzija ovog poređenja za tri dana je trbuh i listove izuzela samo kod Full Body.

## Testovi

Server 2450 → 2455: redosled u katalogu (5 slučajeva). Klijent 895 → 923: tok čarobnjaka (23), dugme na šablonu (1), ulazi sa ekrana „Trening“ (2) i povratak
posle unosa maksimuma (2).
