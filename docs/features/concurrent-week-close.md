# Dva istovremena obračuna iste nedelje ili naloga

## Problem

Završavanje, preskakanje i ispravka treninga čitaju nedelje i granice volumena, pa ih upisuju na
osnovu pročitanog. Dva takva zahteva istog naloga mogla su da teku uporedo (dva uređaja, ili dva
treninga završena u istom trenutku):

- ako mišić još nije imao lični red granica, oba su ga dodavala i jedan završetak je vraćao grešku
  servera;
- ako ga je imao, drugi upis je prepisivao prvi, pa se pomeraj jedne nedelje gubio;
- ako su to bila poslednja dva treninga iste nedelje, nijedan nije video da je nedelja gotova.

## Rešenje

`AccountTrainingLock`: završavanje, preskakanje, ispravka i vraćanje granica prvo zaključaju red
naloga, izmenom koja ništa ne menja, i drže ga do kraja transakcije. Drugi zahtev istog naloga
čeka, pa čita ono što je prvi upisao. Zahtevi različitih naloga ne čekaju jedan na drugi.

Zaključavanje je prva naredba transakcije. Uzeto kasnije, dva zahteva bi mogla da drže po red koji
onom drugom treba i da čekaju zauvek.

## Provera

- `AccountTrainingLockTests`: u sva četiri slučaja prva naredba je zaključavanje, unutar
  transakcije.
