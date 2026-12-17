# Odjava posle 1 sata bez korišćenja

## Problem

Vlasnik je aplikaciju instalirao na telefon i posle par dana prijavio: odradi trening, izađe, obriše keš
telefona, a sledeći put se aplikacija otvori **prijavljena i na ekranu na kome je stao**. U novom
pregledaču je tražila prijavu.

To je bilo pravilo, a ne greška (#135): prijava je trajala 30 dana od poslednjeg obnavljanja, a tokeni
stoje u `localStorage`, koji brisanje keša ne dira (briše ga tek „obriši podatke sajta“ ili drugi
pregledač). Instalirana aplikacija se uz to otvara na poslednjoj adresi.

Vlasnik je izabrao: **odjava posle 1 sata bez korišćenja**, i dok trening traje, a posle ponovne
prijave ide se na Trening, ne na poslednji ekran.

## Rešenje

Dve granice, jer jedna ne bi bila dovoljna.

**Telefon odjavljuje tačno posle 60 minuta bez dodira** (`core/auth/idle-sign-out.ts`):

- Vreme poslednjeg dodira (`pointerdown`, `keydown`, `touchstart`) stoji u `localStorage` pod
  `strength-planner.last-activity` (`last-activity.ts`). Upisuje se najviše jednom u 30 sekundi i pri
  svakoj prijavi. Deli ga više tabova, pa korišćenje jednog čuva i ostale. Ako telefon odbije upis
  (pun, privatni prozor), vreme ostaje u memoriji, inače bi svaka provera odjavila.
- Provera se ne oslanja na tajmer, jer zaključan telefon i aplikacija u pozadini tajmere ne pokreću.
  Čita sat: pri pokretanju (u `provideAppInitializer`, pre prve navigacije), kad se aplikacija vrati u
  prvi plan (`visibilitychange`, `pageshow`, `focus`), na svaki dodir **pre** nego što se dodir računa, i
  jednom u minuti dok je ekran otvoren.
- Odjava ide kroz `AuthService.logout()`, pa se gasi i prijava na serveru.
- Pri pokretanju se adresa zaštićenog ekrana zamenjuje sa `/login` pre nego što je ruter pročita, pa
  guard nema šta da zapamti kao `returnUrl`, a prijava vodi na `/workout`. Javna stranica (politika
  privatnosti, link iz poruke) ostaje gde jeste.
- Prijava od pre ove izmene nema zapisano vreme i odjavljuje se jednom, pri prvom otvaranju posle
  ažuriranja.

**Server gasi prijavu posle 75 minuta bez obnavljanja** (`RefreshTokenPolicy.DefaultIdleMinutes`), a
pristupni token traje 15 minuta umesto 60:

- Server ne vidi dodire, samo obnavljanja, a obnavljanje se desi tek kad pristupni token istekne. Zato
  je granica servera 60 + trajanje pristupnog tokena: poslednje obnavljanje je najviše 15 minuta starije
  od poslednjeg zahteva, pa server nikada ne odjavi pre telefona nekoga ko šalje zahteve.
- Granica servera postoji za uređaj koji provere na telefonu ne radi, na primer za kopiran token. Pre
  je takav token važio do 30 dana, sada najviše 75 minuta.
- `JwtSettings.LifetimeProblem()` se proverava pri pokretanju: ako je rok prijave kraći od 60 minuta +
  pristupni token, API ne kreće i kaže zašto.
- Migracija `ShortenLoginSessions` skraćuje postojeće prijave na najviše 75 minuta. Rok se inače
  postavlja tek pri obnavljanju, pa bi prijava koja se više ne obnavlja važila još do 30 dana.

Podešavanje `RefreshExpiryDays` je zamenjeno sa `RefreshIdleMinutes` (`appsettings.json`,
`docker-compose.yml` kao `JWT_REFRESH_IDLE_MINUTES`, `.env.example`).

## Šta ostaje kako je bilo

- **Serije koje čekaju na telefonu se ne gube.** Čuvaju se po nalogu i šalju se posle sledeće prijave
  istim nalogom. Odjava zbog neaktivnosti ne briše red; pita se samo pri ručnoj odjavi, kao i do sada.
- Dok se aplikacija koristi, prijava ne ističe: istekao pristupni token se sam obnovi i serija se upiše.
- Prijava otiskom ili licem (#172) radi kao i pre, pa je ponovna prijava jedan dodir.

## Granični slučaj, namerno ostavljen

Server se računa od poslednjeg **zahteva**, telefon od poslednjeg **dodira**. Ko sat vremena samo
lista ekran bez ijednog zahteva serveru, mogao bi da bude odjavljen sa servera između 60. i 75.
minuta, iako ga telefon još računa kao aktivnog. Sledeći zahtev bi tada tražio prijavu. Za aplikaciju
u kojoj se svaka serija šalje serveru to se praktično ne dešava, a zatvaranje te rupe bi tražilo
obnavljanje na dodir, što je složenije od problema.

## Tekstovi

- Politika privatnosti: prijava ističe posle 1 sata; uređaj čuva i vreme poslednjeg korišćenja.
  `PrivacyPolicy.Version` je 2026-12-17, jer se promenilo koliko dugo se čuva zapis o prijavi.
- `HowToUseApp.md`, „Koliko traje prijava“.
- `docs/security.md`, `docs/deployment-security.md`, `.env.example`.
- `docs/uputstvo-hetzner.md`, korak 15: **`.env` napravljen pre ove verzije ima
  `JWT_EXPIRY_MINUTES=60`, sa kojim API odbija da se pokrene.** Uputstvo daje dve `sed` komande koje to
  ispravljaju pre `docker compose up -d`.

## Provera

- Server 2272 → 2281 testova, klijent 690 → 705; `npm run build` prolazi.
- **Revert merenja** (pravilo vraćeno, pa testovi, pa kod vraćen):

  | Vraćeno pravilo | Pada |
  | --- | --- |
  | Dodir se računa bez provere (prvi dodir posle sati „oživi“ prijavu) | 1 |
  | Prijava ne upisuje vreme (sveža prijava odmah odjavljena starim vremenom) | 1 |
  | Pri pokretanju se adresa ne menja (prijava vraća na stari ekran) | 1 |
  | Bez rezervne kopije u memoriji (telefon koji ne upisuje odjavljuje stalno) | 1 |
  | Prijava bez zapisanog vremena se ne odjavljuje | 1 |
  | `IdleSignOut.start()` nije pozvan iz inicijalizatora | 1 |
  | Server: rok prijave opet 30 dana | 3 |

  Test za inicijalizator je dodat posle prvog kruga merenja: servis pravi samo inicijalizator, pa bi bez
  njega ceo paket ostao zelen i bez ijedne odjave (isti oblik kao wake lock u rundi 19).
- **Uživo** (API i web lokalno, test nalog, vreme poslednjeg dodira pomereno u `localStorage`):
  - posle prijave: pristupni token važi 15 minuta, prijava u bazi 75;
  - `/profile`, 61 minut, ponovno otvaranje: `/login` bez `returnUrl`, tokeni i vreme obrisani, a red u
    `LoginSessions` za taj uređaj obrisan (ostala je samo prijava koju je napravila registracija);
  - ponovna prijava vodi na `/workout`;
  - `/profile`, 59 minuta, ponovno otvaranje: ostaje prijavljen na Profilu;
  - povratak u otvorenu aplikaciju (`visibilitychange`) posle 61 minuta: `/login`.
- API pokrenut sa `Jwt__ExpiryMinutes=60` odbija start porukom
  „Jwt:RefreshIdleMinutes (75) mora biti bar 120…“.
- Migracija je primenjena na razvojnu bazu; tamo u tom trenutku nije bilo nijedne prijave, pa nije
  imala šta da skrati. Njeno dejstvo na produkciji se vidi posle deploy-a: nijedna prijava ne ističe
  kasnije od 75 minuta posle migracije.
- **Nije provereno na pravom telefonu.** Ponašanje instalirane aplikacije posle zaključavanja i
  povratka (`visibilitychange`, `pageshow`) proverava vlasnik posle deploy-a.
