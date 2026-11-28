# Izvoz podataka

Politika privatnosti obećava kopiju podataka, a rukovalac je zahtev morao da ispuni ručno iz baze.

## Kako radi

Podešavanja → „Moji podaci“ → „Preuzmi podatke“ (`GET /api/auth/export`, samo prijavljen korisnik, ista
granica broja zahteva kao prijava). Fajl `strength-planner-podaci.json` ima:

- `account` (adresa, potvrda, pristanak) i `signIns` (vreme prijave i isteka);
- po jedan odeljak za svaku tabelu sa korisnikovim redovima, sa svim kolonama; slika profila kao base64;
- `exerciseNames` i `muscleGroupNames`, da se oznake u redovima mogu pročitati.

Nisu uključeni heš lozinke, bezbednosni pečat, heševi tokena i stanje zaštite od pogađanja lozinke (broj
neuspelih prijava i zaključavanje): služe proveri i zaštiti prijave.

## Da ostane potpun

Testovi prolaze kroz EF model:

- svaka tabela sa filterom vlasništva mora imati odeljak u izvozu, sa redom prijavljenog naloga i bez
  ijednog tuđeg;
- svaka tabela bez filtera mora biti imenovana, sa razlogom;
- svaka kolona naloga i prijave mora biti u izvozu ili imenovana kao izostavljena, sa razlogom.

Nova tabela, ili nova kolona naloga ili prijave, zato obara test dok se ne odluči gde ide. Nova kolona
ostalih tabela ulazi u izvoz sama. Nalog i prijave nemaju filter vlasništva,
pa ih drže samo uslovi u upitima; test izvozi oba probna naloga i poredi koji je red dobio koji.

## Šta nije urađeno

- Zapisi servera (IP adresa, vreme zahteva) nisu u fajlu. Politika privatnosti i uputstvo za isporuku
  kažu da se traže na kontakt adresi.
- Nema uvoza tog fajla nazad.
- Fajl nije šifrovan; čuvanje preuzetog fajla je na korisniku.
