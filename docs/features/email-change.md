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
- **Zauzeta adresa**: isti odgovor kao za slobodnu (202), bez čuvanja, bez poruke, uz isti utrošak vremena (jedno
  heširanje). Ko pogreši samo ne dobije link. Bez poruke vlasniku te adrese, da ne troši iz granice.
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
- Dve vrste poruka koje se šalju zajedno imaju razmak od 2 minuta po (nalogu, vrsti) kao sve ostale, pa drugi zahtev odmah
  posle prvog ne šalje ništa (a zamenio je adresu na čekanju: tada treba zatražiti iznova). Obaveštenje posle promene se ne
  zadržava, kao ni ono o lozinki.
- **Privatnost**: obaveštenje o novoj vrsti čuvanja (adresa na čekanju do 24 h) i novim porukama; `PrivacyPolicy.Version` je
  `2026-12-02`. Vlasnik odlučuje kako obavestiti postojeće korisnike (`docs/deployment-security.md`).
- Izvoz podataka nosi `pendingEmail`; `deploy/*.sql` traže po `NormalizedEmail`, pa posle promene operater traži novu
  adresu.

## Provera

- `EmailChangeTests` (32): zahtev čuva čekanje i šalje tačno dve poruke tačnim primaocima, bez adresa i bez linka u
  upozorenju; pogrešna lozinka se broji po (nalog, adresa); zauzeta i ista adresa; pošta isključena; zamena zahteva;
  potvrda menja adresu i korisničko ime, gasi pristupni token i prijave, stara adresa ne može da se prijavi, nova može;
  link važi jednom; pogađanje lozinke na stranici zaustavlja adresu a ne vlasnika; istekao link; otkazivanje; nova lozinka
  poništava link; linkovi drugih namena nisu zamenljivi; adresa zauzeta u međuvremenu; maskiranje; granice poruka; rute.
- Vraćanje pravila: bez `user.UserName = pending`, bez gašenja prijava i sa obaveštenjem poslatim na novu adresu padaju
  3 testa (celina testa potvrde i dva o obaveštenju).
- Ceo server 2196, klijent 607; produkcioni build prolazi.
- **Uživo**, na pokrenutom API-ju i Angular razvojnom serveru, sa poštom upisanom u folder (`Mail__PickupDirectory`,
  nijedna prava poruka): registracija → potvrda → prijava → kartica u Podešavanjima → `Čeka potvrdu: n***@example.test` →
  link iz foldera → stranica za potvrdu → profil sa novom adresom. Posle: prijava starom adresom 401, novom 200; u
  folderu četiri poruke (potvrda registracije, link na novu, upozorenje na staru bez linka, obaveštenje na staru). Probni
  nalog je obrisan.

## Poznata ograničenja

- Brzo ponovljen zahtev (u roku od 2 minuta) menja adresu na čekanju, a ne šalje poruku: korisnik mora da sačeka i zatraži
  ponovo. Ekran to ne kaže posebno.
- Token svrhe `ChangeEmail:<adresa>` je obrazac iz Identity-ja koji se ovde ponavlja radi provere linka pre lozinke; test
  potvrde bi pao ako se promeni.
- Trka dve potvrde iste adrese oslanja se na jedinstveni indeks; nije izvedena uporedo na PostgreSQL-u, samo kroz test sa
  zauzetom adresom.
- Prava pošta nije probana (Scaleway, Gmail): HTML poruke tri nove vrste proveravaju se samo kao tekst i HTML iz istih
  blokova. Posle isporuke jedna prava promena troši tri od dnevnih devet poruka.
