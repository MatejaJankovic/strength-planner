# Izvoz podataka

Politika privatnosti obećava kopiju podataka, a rukovalac je zahtev morao da ispuni ručno iz baze.

## Kako radi

Podešavanja → „Moji podaci“ → „Preuzmi podatke“ (`GET /api/auth/export`, samo prijavljen korisnik, ista
granica broja zahteva kao prijava). Fajl `strength-planner-podaci.json` ima:

- `account` (adresa, potvrda, pristanak) i `signIns` (vreme prijave i isteka);
- po jedan odeljak za svaku tabelu sa korisnikovim redovima, sa svim kolonama; slika profila kao base64;
- `exerciseNames` i `muscleGroupNames`, da se oznake u redovima mogu pročitati.

Nisu uključeni heš lozinke, bezbednosni pečat i heševi tokena: služe proveri prijave i nisu podaci o
korisniku.

## Da ostane potpun

Test prolazi kroz EF model: svaka tabela sa filterom vlasništva mora imati odeljak u izvozu, sa redom
prijavljenog naloga i bez ijednog tuđeg. Nova korisnička tabela obara test dok se ne doda.

## Šta nije urađeno

- Nema uvoza tog fajla nazad.
- Fajl nije šifrovan; čuvanje preuzetog fajla je na korisniku.
