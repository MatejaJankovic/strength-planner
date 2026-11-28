# Zapisi u isporuci i tip manifesta

## SQL u zapisima

API je u isporuci beležio svaku SQL naredbu (`Information`). Zapisi su rasli, a rotacija (3 × 10 MB) je
zbog toga brže brisala ono što zaista treba. Kategorija `Microsoft.EntityFrameworkCore.Database.Command` je
sada na `Warning`: neuspele naredbe i dalje se vide. U razvoju ostaje `Information`
(`appsettings.Development.json`). Test `LoggingConfigurationTests` čita oba fajla.

## Manifest

nginx iz isporuke ne poznaje nastavak `.webmanifest`, pa ga je slao kao `application/octet-stream`. Sada ga
šalje kao `application/manifest+json`, bez dugog keširanja.

## Provera web slike u CI-ju

Nijedna provera dotad nije pokretala nginx. Nov posao „Web slika“ (`scripts/check-web-image.py`) gradi sliku,
pokreće je i proverava tipove fajlova, keširanje, bezbednosna zaglavlja i da fajl koji ne postoji daje 404.
Lokalno nije pokrenut, jer osnovne slike nisu preuzete.
