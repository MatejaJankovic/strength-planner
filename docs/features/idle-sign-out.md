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

- Vreme poslednjeg dodira (`pointerdown`, `keydown`, `touchstart`, a na računaru i `wheel`, jer
  skrolovanje točkićem ne izaziva ostale) stoji u `localStorage` pod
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

**Server gasi prijavu posle 4 sata bez obnavljanja** (`RefreshTokenPolicy.DefaultIdleMinutes`), a
pristupni token traje 15 minuta umesto 60:

- Granica servera postoji za uređaj koji provere na telefonu ne radi, na primer za kopiran token. Pre
  je takav token važio do 30 dana, sada najviše 4 sata.
- **Zašto 4 sata, a ne sat.** Server ne vidi dodire, samo zahteve, a trening u teretani bez signala ne
  šalje nijedan: serije čekaju na telefonu, a svaki dodir drži uređaj prijavljenim. Prva verzija je
  imala najkraću granicu koja staje (sat + jedan pristupni token, 75 minuta), i pregled je našao da
  takav trening duži od sata gasi prijavu iza leđa vežbača: kad se signal vrati, prvi zahtev traži
  prijavu usred treninga (serije se ne gube). Vlasnik je izabrao 4 sata.
- Najkraća dozvoljena granica ostaje sat + trajanje pristupnog tokena: obnavljanje se desi tek kad
  pristupni token istekne, pa je poslednje obnavljanje najviše toliko starije od poslednjeg zahteva.
  `JwtSettings.LifetimeProblem()` se proverava pri pokretanju; kraća prijava, i API ne kreće i kaže zašto.
- Pristupni token se prihvata tačno koliko traje: `ClockSkew` je nula (podrazumevano je 5 minuta, pa je
  token od 15 minuta važio 20, a gornji račun je bio pogrešan za tih 5). Isti server izdaje i proverava
  token, pa nema drugog sata. Parametri provere su u `JwtSettings.ValidationParameters()`, a test čita
  `Program.cs` da potvrdi da ih API koristi.
- Migracija `ShortenLoginSessions` skraćuje postojeće prijave na najviše 4 sata. Rok se inače
  postavlja tek pri obnavljanju, pa bi prijava koja se više ne obnavlja važila još do 30 dana.

Podešavanje `RefreshExpiryDays` je zamenjeno sa `RefreshIdleMinutes` (`appsettings.json`,
`docker-compose.yml` kao `JWT_REFRESH_IDLE_MINUTES`, `.env.example`).

## Šta ostaje kako je bilo

- **Serije koje čekaju na telefonu se ne gube.** Čuvaju se po nalogu i šalju se posle sledeće prijave
  istim nalogom. Odjava zbog neaktivnosti ne briše red; pita se samo pri ručnoj odjavi, kao i do sada.
- Dok se aplikacija koristi, prijava ne ističe: istekao pristupni token se sam obnovi i serija se upiše.
- Prijava otiskom ili licem (#172) radi kao i pre, pa je ponovna prijava jedan dodir.

## Granični slučaj, namerno ostavljen

Server se računa od poslednjeg **zahteva**, telefon od poslednjeg **dodira**. Ko sve vreme koristi
aplikaciju, a 4 sata ne pošalje nijedan zahtev (trening bez signala duži od toga), biće odjavljen sa
servera iako ga telefon još računa kao aktivnog; prvi zahtev posle toga traži prijavu, a serije ostaju
na telefonu. Kraćim rokom ovaj slučaj nastaje već posle sata, a dužim kopiran token važi duže; 4 sata su
izbor vlasnika.

## Tekstovi

- Politika privatnosti: uređaj odjavljuje posle 1 sata, zapis na serveru ističe najkasnije 4 sata posle
  poslednjeg korišćenja; uređaj čuva i vreme poslednjeg korišćenja.
  `PrivacyPolicy.Version` je 2026-12-17, jer se promenilo koliko dugo se čuva zapis o prijavi.
- `HowToUseApp.md`, „Koliko traje prijava“.
- `docs/security.md`, `docs/deployment-security.md`, `.env.example`.
- `docs/uputstvo-hetzner.md`, korak 15: `.env` napravljen pre ove verzije ima `JWT_EXPIRY_MINUTES=60`
  (pristupni token od sat vremena) i `JWT_REFRESH_EXPIRY_DAYS=30` (više se ne čita). Blok za novu verziju
  ima dve `sed` komande koje to ispravljaju pre `docker compose up -d`, bez efekta kada nema šta da promene.

## Provera

- Brojevi testova na kraju grane su u PR-u; ovde je ono što je izmereno.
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
  | Bez provere „niko nije prijavljen“ (odjava na stranici bez prijave) | 1 |
  | Bez `pageshow` i `focus` | 2 |
  | Samo `pointerdown` kao korišćenje | 3 |
  | `ClockSkew` podrazumevan | 1 |
  | `Program.cs` pravi svoje parametre provere | 1 |

  Test za inicijalizator je dodat posle prvog kruga merenja: servis pravi samo inicijalizator, pa bi bez
  njega ceo paket ostao zelen i bez ijedne odjave (isti oblik kao wake lock u rundi 19). Pet redova ispod
  serverskog dodao je pregled: pre njega su sve te mutacije ostavljale paket zelenim. Prvi pokušaj tih
  merenja je i sam bio pogrešan, jer je `git checkout` posle prve mutacije vratio i necommit-ovanu izmenu
  (`wheel`), pa su brojevi mereni na pogrešnom kodu; ponovljeni su posle commit-a (lekcija iz runde 12).
- **Uživo** (API i web lokalno, test nalog, vreme poslednjeg dodira pomereno u `localStorage`):
  - posle prijave: pristupni token važi 15 minuta, prijava u bazi 75 (tada je granica bila 75 minuta);
  - `/profile`, 61 minut, ponovno otvaranje: `/login` bez `returnUrl`, tokeni i vreme obrisani, a red u
    `LoginSessions` za taj uređaj obrisan (ostala je samo prijava koju je napravila registracija);
  - ponovna prijava vodi na `/workout`;
  - `/profile`, 59 minuta, ponovno otvaranje: ostaje prijavljen na Profilu;
  - povratak u otvorenu aplikaciju (`visibilitychange`) posle 61 minuta: `/login`.
- API pokrenut sa `Jwt__ExpiryMinutes=60` (uz tadašnjih 75 minuta) odbija start porukom
  „Jwt:RefreshIdleMinutes (75) mora biti bar 120…“. Sa 4 sata isti `.env` se pokreće.
- Migracija: SQL je pušten na veštačkim prijavama u transakciji koja je poništena (`ROLLBACK`). Tada je
  granica bila 75 minuta: prijave od 30 dana i 2 sata pale su na 75 minuta, a one od 10 i 57 minuta
  ostale su netaknute. Na razvojnu bazu je migracija primenjena u verziji sa 75 minuta, kada tamo nije
  bilo nijedne prijave; tekst je posle toga promenjen na 4 sata, pa razvojna baza ništa nije izgubila.
  Ponovljeno sa 4 sata, isto u poništenoj transakciji: 30 dana i 5 sati → 240 minuta, 3 sata i 10 minuta
  netaknuti.
- **Nije provereno na pravom telefonu.** Ponašanje instalirane aplikacije posle zaključavanja i
  povratka (`visibilitychange`, `pageshow`) proverava vlasnik posle deploy-a.
