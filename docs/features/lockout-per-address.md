# Zaključavanje prijave po paru (nalog, adresa)

## Problem

Identity je zaključavao nalog posle pet pogrešnih lozinki, na pet minuta, za sve. Ko god je znao tuđu adresu mogao je
da pogađa sa bilo kog mesta i da vlasnika drži zaključanog koliko hoće: pet pokušaja na svakih pet minuta. Aplikacija
je od 1. 12. 2026 na internetu, pa je ovo bilo otvoreno kao „pre javnog puštanja" od treće runde.

## Rešenje

`PasswordGuessLimiter` (jedan na aplikaciju, u memoriji) broji pogrešne lozinke po paru (nalog, adresa). Peta pogrešna
sa iste adrese za isti nalog odbija tu adresu za taj nalog pet minuta. Vlasnik koji se prijavljuje sa svoje adrese nije
pogođen, a ko pogađa sa jedne adrese zaustavljen je kao i pre.

- Adresu daje `IClientAddress` (API: adresa veze posle zaglavlja koje postavlja proxy, ista vrednost po kojoj ograničenje
  broja zahteva deli budžet).
- Isti čuvar štiti prijavu, promenu lozinke, brisanje naloga i potvrdu adrese: sva četiri proveravaju lozinku, pa bi
  ostavljeno mesto bilo orakl za pogađanje.
- Odbijanje daje istu poruku kao pogrešna lozinka, i troši isto vreme (heširanje), kao i ranije.
- Ispravna lozinka briše ono što je ta adresa nabrojala. Nova lozinka postavljena preko linka iz pošte briše sve adrese
  tog naloga: ko ima link dokazao je da je vlasnik.
- Identity-jevo zaključavanje je isključeno (`Lockout.AllowedForNewUsers = false`); polja `AccessFailedCount` i
  `LockoutEnd` ostaju u bazi i više ništa ne znače.
- Adresa je IPv4 adresa (zapis `::ffff:a.b.c.d` je ista adresa), a IPv6 adresa je cela njena /64 mreža: jedan pretplatnik
  dobija celu /64 i inače bi svaki pokušaj imao svoj broj. `HttpContextClientAddress.Normalize`.
- Pogrešni pokušaji starije od 30 minuta se ne broje sa novim; par se zaboravlja posle istih 30 minuta, a čišćenje
  ide najviše jednom u minuti. Tabela čuva najviše 100.000 parova; preko toga se nov par ne broji (vlasnik nikad nije
  odbijen zbog toga).

## Provera

- `PasswordGuessingTests`: pet pogrešnih odbija i ispravnu lozinku sa te adrese; vlasnik sa druge adrese se prijavljuje i
  posle petnaest tuđih pokušaja; odbijanje prestaje posle pet minuta (granica sekundu pre i posle); ispravna lozinka
  briše brojanje; promena lozinke je čuvana isto.
- Isto važi za brisanje naloga i potvrdu adrese (`PasswordGuessingTests`, `PasswordGuessingMailTests`); nova lozinka
  iz pošte briše odbijanje za sve adrese; postojeće prijave ostaju (`SignedInAccountTests`).
- `ClientAddressTests`: IPv4 u IPv6 zapisu, /64 za IPv6, dva pretplatnika ostaju razdvojena.
- `PasswordGuessLimiterTests`: peta greška blokira samo taj par; blok se ne produžava; posle bloka se broji ispočetka;
  `ClearAccount` briše sve adrese jednog naloga i nijedan tuđi; nepoznata adresa je jedna adresa.
- Vraćanje na committed stablu, ključ bez adrese (što je stari ponašanje): padaju 4 od 11, uključujući oba testa koja
  tvrde da vlasnik ostaje prijavljen.
- Uživo, na pokrenutom API-ju i razvojnoj bazi, sa dve stvarno različite adrese (`127.0.0.1` i `::1`): pet pogrešnih sa
  prve, pa ispravna lozinka sa prve daje 401, a ista sa druge 200. `X-Forwarded-For` se lokalno ne poštuje (petlja nije
  poverljiv proxy), pa je to jedini način da se dve adrese razlikuju bez proxy-ja. Probni nalozi su obrisani.
- Ceo server: 2154 testa prolaze.

## Poznata ograničenja

Navedena na jednom mestu, u `docs/security.md`, „Šta ostaje otvoreno“: brojač je po paru i u memoriji, jedna instanca
servera, i zbirnog ograničenja po nalogu nema (namerno). Dve osobe iza iste adrese dele brojač za isti nalog, isti
kompromis kao kod ograničenja broja zahteva.
