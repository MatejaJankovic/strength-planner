# Odjava prekida zahteve u toku

## Problem

Odjava prazni sve keševe vezane za nalog (`AuthService.resetUserCaches`), ali zahtev koji je već bio poslat
nije prekidala. Odgovor koji stigne posle odjave prošao je kroz `tap` servisa i ponovo upisao podatke
prethodnog naloga u keš (`ExerciseService`, `OneRepMaxService`, aktivni plan). Na istom uređaju sledeći
korisnik je mogao da ih vidi do osvežavanja stranice. Isto važi kada se prijavi drugi nalog dok je zahtev u letu.
Ovo je bila poznata otvorena stavka u `docs/security.md` od treće runde.

## Rešenje

- `AuthService.sessionEnded$` javlja kad se prijava gasi ili kad se prijavi drugi nalog. Javlja se na početku
  `resetUserCaches`, pre pražnjenja: obrnutim redom bi odgovor koji stigne između to dvoje ponovo napunio keš.
- `authInterceptor` stavlja `takeUntil(sessionEnded$)` na samo slanje, i prvo i ponovljeno posle obnavljanja.
  `HttpClient` tada otkazuje zahtev, pa nikakav odgovor ne stiže do servisa.
- Obrada 401 je **ispod** otkazivanja. Zahtev koji sam ugasi prijavu (token se ne može obnoviti) i dalje dobija
  svoju grešku; da je otkazivanje na kraju lanca, `endSession()` iz te obrade bi ga ućutkalo.
- Pozivi prijave, registracije, obnavljanja i odjave u presretaču ne dobijaju token i ne otkazuju se, pa
  prijava koja sama izaziva promenu naloga ne otkazuje samu sebe.

## Provera

- `session-end-aborts.spec.ts`: odgovor posle odjave ne puni keš vežbi ni maksimuma; prijava drugog naloga
  prekida zahtev prethodnog; zahtev koji sam gasi prijavu dobija grešku; običan odgovor i dalje puni keš.
- Vraćanje na committed stablu (bez `takeUntil` u presretaču): padaju 3 od 55 testova u `core/auth`, i to
  tri koja tvrde otkazivanje. Preostala dva (greška i običan odgovor) prolaze i bez izmene, i to je njihov smisao:
  čuvaju ponašanje koje nije smelo da se promeni.
- Ceo klijentski paket: 584 testa prolaze; produkcioni build prolazi (tri stara upozorenja o veličini stilova).
- Nije proveravano u pregledaču: izmena nije vidljiva na ekranu, a trka se u pregledaču teško izaziva.

## Poznata ograničenja

- Zahtev koji čeka obnavljanje tokena u trenutku odjave nije pod `takeUntil`; on se ili završava greškom (token
  više ne postoji) ili se ne šalje ponovo kada je nalog drugi (provera `accountOf` već postoji u presretaču).
- Otkazan zahtev završava bez vrednosti i bez greške. Ekran koji bi tada ostao na „učitava se" nije proveren:
  odjava vodi na `/login`, a pri prijavi drugog naloga na istom uređaju ekrani prethodnog više ne postoje.
