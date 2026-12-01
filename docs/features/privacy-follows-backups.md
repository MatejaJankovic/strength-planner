# Politika privatnosti prati rezervne kopije

Vlasnik je 1. decembra 2026. odlučio da server pusti bez Storage Box-a, dakle bez rezervnih kopija.
Politika privatnosti i ekran za brisanje naloga uvek su tvrdili da kopije postoje.

## Šta se promenilo

- Server kaže da li pravi kopije (`Privacy__Backups`), a postavlja ga `docker-compose.backup.yml`,
  isti fajl koji dodaje servis za kopije. Ručnog podešavanja nema.
- Bez kopija politika kaže da se ne prave, da obrisani podaci zato ne ostaju u njima i da se posle
  gubitka servera ništa ne može vratiti. Ne pominje šifrovanje, rokove ni vraćanje.
- Sa kopijama tekst je isti kao ranije.
- Rečenica o kopijama uz brisanje naloga vidi se samo kada se kopije prave.
- `check-compose.py` proverava oba smera: sa fajlom za kopije mora da bude uključeno, bez njega ne sme.

Verzija politike ostaje 2026-12-01: aplikacija još nije puštena, pa nijedan korisnik nije pristao na
raniji tekst.

## Šta ovo znači

Bez kopija kvar ili brisanje servera briše sve naloge i treninge. Korisnik može sam da preuzme svoje
podatke u Podešavanjima.
