# Nadzor dostupnosti: `/api/health`

## Problem

Niko nije primećivao da sajt padne, a nema ni rezervnih kopija. Postojao je samo `docker compose ps`, i to samo za bazu:
`api`, `web` i `caddy` nemaju proveru zdravlja, pa zaglavljen ili ponovo pokretan API stoji kao običan „Up". Najbliže
proveri bio je `GET /api/privacy`, koji dokazuje lanac Caddy, nginx i API, ali ne i bazu.

## Rešenje

- `HealthController` (`GET` i `HEAD /api/health`): anoniman, poziva `CanConnectAsync` sa rokom od 5 s i odgovara
  `200 {"status":"ok"}` ili `503 {"status":"unavailable"}`. Kad rok istekne, `CanConnectAsync` baca
  `OperationCanceledException` umesto da vrati `false` (izmereno nad paketima iz projekta); prvi nacrt je zato vraćao 500
  tačno kad baza kasni. Sada je i to 503, a odlazak posetioca (njegov sopstveni token) i dalje propagira. Razlog (odbijena veza, pogrešna adresa) se ne vraća: za
  to su zapisi servera. HEAD je tu jer neki servisi pitaju sa HEAD ako se ne kaže drugačije.
- Sopstvena granica `health` u `Program.cs`: 30 u minuti po adresi. Svaki anonimni zahtev otvara vezu ka bazi, pa bez
  granice to ne bi smelo biti javno; jedna provera na nekoliko minuta je daleko ispod.
- Nema zapisa po proveri: API uopšte ne beleži uspešne zahteve.
- Uputstvo: `docs/uputstvo-hetzner.md`, korak 15, „Nadzor sajta" sa postupkom za UptimeRobot (GET, 5 minuta, upozorenje
  na email, i kako se probom zaustavlja `web` da se vidi da alarm stiže); `docs/deployment-security.md`, „Nadzor".
- Servis spolja dobija samo javni URL, nikakve podatke korisnika: politika privatnosti se ne menja.

## Provera

- `HealthEndpointTests` (7): anoniman, sopstvena politika, `GET` i `HEAD` na `api/health`, `ok` sa živom bazom,
  `503` i samo `Status` sa bazom koja ne odgovara (PostgreSQL na portu na kome niko ne sluša), `503` kad rok od
  5 s istekne (nulti rok), neprijavljivanje posetioca koji ode kao pad baze, i da je politika zaista registrovana u
  `Program.cs`. Uklanjanje obrade otkazivanja ruši test sa rokom.
- Uživo, na pokrenutom API-ju: `GET` daje `200` i telo `{"status":"ok"}` sa bezbednosnim zaglavljima i `no-store`,
  `HEAD` daje `200`, a u 35 brzih poziva 28 prođe i 7 dobije `429` (granica od 30 u minuti). U zapisima nema nijedne
  linije o proveri.
- Ceo server prolazi.

## Poznata ograničenja

- `503` nije viđen uživo, samo kroz test: lokalnu bazu nisam gasila. Proveri ga posle isporuke privremenim
  `docker compose stop db` (sajt tada daje `503` na `/api/health`), pa `docker compose start db`.
- Provera ne vidi poštu: ako Scaleway odbija poruke, `/api/health` je i dalje `ok`. To se vidi samo u zapisima
  (`docker compose logs api`).
- UptimeRobot nije isproban; koraci u uputstvu su napisani iz sećanja na njihov sajt, nazivi polja i ponuđene metode mogu
  da se razlikuju (besplatan nivo možda pita samo sa HEAD, što sajt podržava).
