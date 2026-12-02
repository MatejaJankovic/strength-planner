# Promena email adrese

## Problem

Adresa se nije mogla promeniti. Ko pogreši adresu pri registraciji, ili promeni pošiljaoca, ostaje vezan za staru, a
adresa nije samo oznaka: na nju stiže potvrda i zaboravljena lozinka. Zato je promena adrese i najčešći put do tuđeg
naloga, pa je pravljena oprezno.

## Šta korisnik vidi

U Podešavanjima, kartica **Email adresa** (samo kada server šalje poštu):

1. Nova adresa i trenutna lozinka → „Pošalji link". Na **novu** adresu stiže link, a na **trenutnu** upozorenje da je
   promena zatražena. Kartica pokazuje „Čeka potvrdu" sa upola skrivenom novom adresom (`n***@primer.com`) i dugme
   „Otkaži".
2. Link otvara `/confirm-email-change`: lozinka naloga, pa „Potvrdi novu adresu". Svi uređaji se odjavljuju, korisnik se
   prijavljuje novom adresom i dolazi na profil; na staru adresu stiže obaveštenje.

## Odluke

- **Tri poruke po promeni** (izbor vlasnika): link na novu, upozorenje na staru odmah, obaveštenje na staru posle.
  Upozorenje odmah je odbrana: vlasnik stiže da reaguje pre potvrde. Granica od 9 poruka dnevno je dovoljna jer je promena
  retka; poruke ne nose nijednu adresu ni ime (pravilo `MailLayoutTests`).
- **Zauzeta adresa**: isto kao za slobodnu u svemu što onaj ko je tražio može da vidi: 202, adresa na čekanju (kartica i
  `GET /api/auth/me`), upozorenje na trenutnu adresu, jedno heširanje. Razlika je samo u poruci sa linkom, koju kompozer
  ne šalje na adresu koja ima nalog. Prva verzija nije čuvala čekanje za zauzetu adresu, pa je `GET /api/auth/me` bio
  orakl (nalaz pregleda); vlasniku te adrese se ne šalje ništa, da ne troši iz granice.
- **Adresa čeka na nalogu** (`PendingEmail`, `PendingEmailRequestedAtUtc`, migracija `AddPendingEmail`), a ne u linku.
  Link nosi samo `uid` i token; token je vezan za adresu koja čeka, pa zamena ili otkazivanje poništava stari link.
  `EmailConfirmed` se ne dira do potvrde: čišćenje nepotvrđenih naloga briše po toj zastavici.
- **Poseban davalac tokena** (`EmailChangeTokenProvider`, 24 h). Identity-jev podrazumevani za promenu adrese se zove
  „Email" i izvodi kod iz bezbednosnog pečata; ovde se ne registruju takvi davaoci, pa je tok bio bez davaoca.
- **Potvrda traži link i lozinku**, kao potvrda registracije, i prvo proverava link (token sa svrhom
  `ChangeEmail:<adresa>`), pa tek onda broji pogrešne lozinke: pogađanje lozinke traži važeći link.
- **Adresa i korisničko ime se menjaju zajedno**, jednim upisom (`user.UserName = adresa` pa `ChangeEmailAsync`): korisničko
  ime je isto što i adresa i nosi jedinstveni indeks. Zauzeta adresa u međuvremenu ruši ceo upis („Ova adresa više nije
  slobodna."), pa nalog ostaje kakav je bio.
- **Poštanski ugovor je proširen**: `IAccountMail.Queue(vrsta, nalog, primalac)`. Kompozer je do sada tražio nalog po
  adresi i slao samo na adresu naloga; nova adresa nema nalog, a stara više nije adresa naloga.
- Razmak od 2 minuta po (nalogu, vrsti) važi kao za sve poruke. Zato se novi zahtev u roku od 2 minuta **odbija porukom**:
  prva verzija ga je primala, zamenila adresu na čekanju, a poruka bi ostala neposlata. Upozorenje se stavlja u red pre
  linka, da dnevna granica prvo potroši ono što je važnije. Obaveštenje posle promene se ne zadržava, kao ni ono o lozinki, i
  stavlja se u red odmah posle promene.
- **Adresa koja čeka se briše**: pri potvrdi, otkazivanju, novoj lozinci i satnim poslom posle 24 sata, kako politika
  privatnosti tvrdi. Adresa se proverava i pravilima Identity-ja već pri zahtevu (osim zauzetosti).
- Link se pravi od adrese kakva je upisana na nalogu, ne od one iz zahteva u redu (token je vezan za nju), pa adresa
  kucana drugim slovima ne dobija link koji ne radi.
- **Privatnost**: obaveštenje o novoj vrsti čuvanja (adresa na čekanju do 24 h) i novim porukama; `PrivacyPolicy.Version` je
  `2026-12-02`. Vlasnik odlučuje kako obavestiti postojeće korisnike (`docs/deployment-security.md`).
- Izvoz podataka nosi `pendingEmail`; `deploy/*.sql` traže po `NormalizedEmail`, pa posle promene operater traži novu
  adresu.

## Provera

- `EmailChangeTests` (40): zahtev čuva čekanje i šalje tačno dve poruke tačnim primaocima, bez adresa i bez linka u
  upozorenju; pogrešna lozinka se broji po (nalog, adresa); zauzeta i ista adresa; pošta isključena; zamena zahteva;
  potvrda menja adresu i korisničko ime, gasi pristupni token i prijave, stara adresa ne može da se prijavi, nova može;
  link važi jednom; pogađanje lozinke na stranici zaustavlja adresu a ne vlasnika; istekao link; otkazivanje; nova lozinka
  poništava link; linkovi drugih namena nisu zamenljivi; adresa zauzeta u međuvremenu; maskiranje; granice poruka; rute.
- Vraćanje pravila: bez `user.UserName = pending`, bez gašenja prijava i sa obaveštenjem poslatim na novu adresu padaju
  3 testa (celina testa potvrde i dva o obaveštenju).
- Ceo server 2204, klijent 607; produkcioni build prolazi. Pregled sa tri nezavisna agenta (bezbednost, server i testovi,
  klijent i dokumentacija) našao je orakl preko `GET /api/auth/me`, adresu koja se nikad ne briše, rupe u testovima
  (provera „link pa lozinka", odbacivanje linka za otkazanu/zamenjenu/isteklu promenu) i sitnice u klijentu; sve je
  ispravljeno ili zapisano ispod.
- **Uživo**, na pokrenutom API-ju i Angular razvojnom serveru, sa poštom upisanom u folder (`Mail__PickupDirectory`,
  nijedna prava poruka): registracija → potvrda → prijava → kartica u Podešavanjima → `Čeka potvrdu: n***@example.test` →
  link iz foldera → stranica za potvrdu → profil sa novom adresom. Posle: prijava starom adresom 401, novom 200; u
  folderu četiri poruke (potvrda registracije, link na novu, upozorenje na staru bez linka, obaveštenje na staru). Probni
  nalog je obrisan.

## Poznata ograničenja

- **Lozinka bez drugog kanala dovoljna je za preuzimanje oporavka** (vidi `docs/security.md`, „Promena adrese"): upozorenje
  na staru adresu stiže, ali bez dugmeta za otkazivanje, a stara adresa ne vraća ništa posle potvrde. Ublažavanja
  (otkazivanje iz upozorenja, povratak stare adrese linkom, kašnjenje potvrde) nisu uvedena jer dodaju trenje; odluka je
  vlasnika.
- Token svrhe `ChangeEmail:<adresa>` je obrazac iz Identity-ja koji se ovde ponavlja radi provere linka pre lozinke; test
  potvrde bi pao ako se promeni.
- Trka dve potvrde iste adrese oslanja se na jedinstveni indeks; nije izvedena uporedo na PostgreSQL-u, samo kroz test sa
  zauzetom adresom.
- Prava pošta nije probana (Scaleway, Gmail): HTML poruke tri nove vrste proveravaju se samo kao tekst i HTML iz istih
  blokova. Posle isporuke jedna prava promena troši tri od dnevnih devet poruka.
