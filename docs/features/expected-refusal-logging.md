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
jedino mesto na kom se vidi. Prelom reda se iz njega uklanja, jer u razlogu ume da stoji naziv koji
je korisnik uneo.

Sve ostalo se beleži kao i do sada, uključujući `ArgumentException` i `UnauthorizedAccessException`:
oni znače da je nešto prošlo proveru zahteva ili prijave, a nije smelo.

## Provera

- `ApiErrorHandlingTests` sklapa isti lanac koji koristi `Program`: odbijanje daje svoj status i
  jedan red nivoa Information, bez zapisa o grešci; ostali izuzeci i dalje daju zapis nivoa Error.

## Ograničenja

Odbijanja koja kontroleri sami pretvaraju u odgovor (prijava, nalog) nisu menjana.
