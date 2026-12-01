# Istovremene izmene treninga istog naloga

## Problem

Završavanje, preskakanje i ispravka treninga čitaju nedelje i granice volumena, pa ih upisuju na
osnovu pročitanog. Dva takva zahteva istog naloga mogla su da teku uporedo (dva uređaja, ili dva
treninga završena u istom trenutku):

- ako mišić još nije imao lični red granica, oba su ga dodavala i jedan završetak je vraćao grešku
  servera;
- ako ga je imao, drugi upis je prepisivao prvi, pa se pomeraj jedne nedelje gubio;
- ako su to bila poslednja dva treninga iste nedelje, nijedan nije video da je nedelja gotova.

Završetak prepisuje i planove narednih treninga. Isto to rade dodavanje, uklanjanje i zamena
vežbe, i upis ili brisanje maksimuma: uporedo sa završetkom jedan zahtev nije nalazio red koji je
drugi obrisao, ili je baza jedan prekidala da razreši zastoj.

## Rešenje

`AccountTrainingLock`: sve te radnje prvo zaključaju red naloga, izmenom koja ništa ne menja, i
drže ga do kraja transakcije. Drugi zahtev istog naloga čeka, pa čita ono što je prvi upisao.
Zahtevi različitih naloga ne čekaju jedan na drugi.

Zaključavanje je prvi upis transakcije. Uzeto kasnije, dva zahteva bi mogla da drže po red koji
onom drugom treba i da čekaju zauvek.

## Provera

- `AccountTrainingLockTests`: za svaku radnju prvi upis u transakciji je zaključavanje reda baš
  tog naloga, a vraćanje granica volumena se i dalje čuva.
- SQLite iz testova ne može da pokaže dva zahteva u isto vreme, pa je to provereno na
  PostgreSQL-u, na privremenoj postavci, uporedo sa starom verzijom. Dva završetka različitih
  nedelja: stara 500 i 200, nova 200 i 200, obe nedelje obračunate. Poslednja dva treninga iste
  nedelje: stara je tri od tri puta ostavila nedelju neobračunatu, nova nijednom.

## Ograničenja

Plan koji se briše ili pravi dok se trening istog naloga završava ovim nije bio obuhvaćen; zatvoreno u [account-lock-plans-and-templates.md](account-lock-plans-and-templates.md).
