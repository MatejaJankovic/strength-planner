# Očekivana odbijanja nisu greške u zapisima

## Problem

Odbijanje kao što je „trening je već završen“ (409), „šablon ne postoji“ (400) ili „zapis nije
nađen“ (404) server je pravio izuzetkom koji hvata ASP.NET rukovalac greškama. On svaki izuzetak
zapiše nivoom Error kao neobrađen, sa celim tragom steka. U zapisima servera se prava greška zato
nije razlikovala od običnog odbijanja.

## Rešenje

`UseApiErrorHandling` (`API/Errors`) hvata `TrainingLogException` i `MesocycleGenerationException`
pre rukovaoca greškama. Odgovor je isti kao ranije, a u zapisima ostaje jedan red nivoa
Information: metoda, putanja, status i razlog. Razlog se u isporuci ne šalje klijentu, pa je zapis
jedino mesto na kom se vidi. Prelomi reda i upravljački znaci se iz njega uklanjaju, jer u razlogu
ume da stoji tekst koji je korisnik uneo.

Sve ostalo se beleži kao i do sada, uključujući `ArgumentException` i `UnauthorizedAccessException`:
oni znače da je nešto prošlo proveru zahteva ili prijave, a nije smelo. Isto važi za odbijanje koje
u sebi nosi drugi izuzetak: šablon čije vežbe nisu u bazi je kvar, iako se odgovara sa 400.

## Provera

- `ApiErrorHandlingTests` sklapa isti lanac koji koristi `Program`: odbijanje daje svoj status i
  jedan red nivoa Information, bez zapisa o grešci; ostali izuzeci i dalje daju zapis nivoa Error.

## Ograničenja

Odbijanja koja kontroleri sami pretvaraju u odgovor (prijava, nalog) nisu menjana.
