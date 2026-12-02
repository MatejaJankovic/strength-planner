# Vizuelne greške na telefonu

Spisak je stigao sa tri snimka ekrana sa telefona, posle objavljivanja. Menja se samo izgled u klijentu.

| Šta se videlo | Uzrok | Ispravka |
|---|---|---|
| Trougao u narandžastom upozorenju na ekranu treninga bio je odsečen | Ikonica pored dugog teksta u `flex` redu se sužavala, a znak se i dalje crtao u punoj veličini | `mat-icon { flex-shrink: 0 }` za celu aplikaciju; ikonica tog upozorenja ima istu veličinu kao susedne |
| Tekst se video kroz donji meni | Pozadina menija bila je 8% providna | Neprozirna pozadina |
| Dugačka email adresa na profilu lomila se usred domena („@gm / ail.com“) | `overflow-wrap: anywhere` bez boljeg mesta za prelom | Ponuđen prelom (`<wbr>`) ispred znaka `@`; tekst adrese je isti, bez razmaka |
| „Gotovo“ na ekranu „Izmeni profil“ izlazilo je iz okvira dugmeta | Zaglavlje podekrana davalo je radnji tačno 44 px | Dugme se širi prema tekstu, a bočne kolone zaglavlja su `1fr` oko naslova |

Uz to je na istom ekranu treninga nađeno da polje za ponavljanja u tamnoj temi ima sivu pozadinu pregledača. Sada
ima boju kartice; u svetloj temi je ostalo belo.

## Šta je izmereno

- Prva verzija ispravke zaglavlja imala je obe bočne kolone fiksno 5,5 rem. Na 320 px se „Izmeni profil“ tada
  lomio u dva reda. Sa `1fr auto 1fr` naslov je u jednom redu i na sredini na 320 i na 375 px (izmereno na
  „Izmeni profil“, „Vežbe“ i „Podešavanja“), a „Gotovo“ staje u dugme.
- Provereno na 375 px u tamnoj temi (profil, izmena profila, trening), na 320 px (zaglavlja, podešavanja bez
  sužene ikonice), i u svetloj temi (trening). Ni na jednom od tih ekrana nema vodoravnog pomeranja.
- Provera kontrasta teme (`scripts/check-theme-contrast.py`): nijedan par ispod praga.
- Klijent 608 testova (nov: mesto preloma adrese i nepromenjen tekst), server 2204, produkcioni build prolazi.
  Ostale ispravke su čist CSS, koji testovi bez rasporeda ne mogu da vide: proveravaju se samo na ekranu.
- Nije provereno na samom telefonu: server se ažurira kada vlasnik odluči.
