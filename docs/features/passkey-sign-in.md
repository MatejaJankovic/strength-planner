# Prijava otiskom ili licem (passkey)

## Problem

Prijava je tražila adresu i dugačku lozinku, na telefonu. Sada uređaj može da se doda kao passkey, pa prijava traži
samo otisak ili lice.

## Odluke vlasnika

- Passkey radi **uz** lozinku.
- Nova lozinka preko „Zaboravljena lozinka?" **briše sve** dodate uređaje: ko oporavlja nalog možda ga oporavlja od
  nekoga ko je dodao svoj uređaj.

## Šta radi

- Ekran za prijavu: „Prijavi se otiskom ili licem", bez adrese (ključ je „discoverable", uređaj ga sam nudi).
- Podešavanja: spisak uređaja, „Dodaj ovaj uređaj" (traži trenutnu lozinku, da ukradena prijava ne postane trajan
  pristup), brisanje na drugi dodir, najviše 10.
- Server: `IPasskeyHandler` iz Identity-ja direktno. `SignInManager` drži izazov u kolačiću, a API ih nema, pa se
  izazov čuva u memoriji (jednokratan, 5 minuta, ograničen broj).
- Tabela `AspNetUserPasskeys` je mapirana ručno (`PasskeyConfiguration`), bez dizanja verzije Identity šeme: nova
  verzija čita se iz servisa aplikacije koje testovi nemaju, i uz to sužava kolone drugih tabela. Migracija
  `AddPasskeys` samo dodaje tabelu i indeks.
- Domen dolazi iz podešavanja (uz TLS iz `APP_DOMAIN`), nikad iz zahteva.

## Provereno

- Server: softverski „uređaj" u testovima (`SoftAuthenticator`: ES256, CBOR, atestacija „none", bez novog paketa) nad
  pravim Identity handlerom i pravim servisima naloga: registracija i prijava; pogrešan origin, cross-origin, domen,
  izazov, vrsta odgovora, bez provere korisnika ili prisustva, loš potpis; brojač koji zaostaje; jednokratnost i istek;
  tuđ i zastareo zahtev za dodavanje; dupli uređaj i granica 10; reset briše (uključujući reset usred prijave); promena
  lozinke zadržava; nepotvrđena adresa; brisanje, izvoz, brisanje naloga.
- Klijent: konverzija WebAuthn JSON-a, servis (anonimne rute bez tokena), kartica, dugme na prijavi.

- Uživo na 375 px, nad API-jem i PostgreSQL-om, sa zamenom za `navigator.credentials` u strani (ključ i potpis
  pravi WebCrypto): dodavanje u Podešavanjima, odjava, prijava otiskom vodi na trening, brisanje na drugi dodir,
  prijava posle brisanja odbijena; nova lozinka preko linka iz poruke u folderu briše uređaj, a izvoz ga pre toga
  navodi bez ključa.

## Šta je pregled našao (i ispravljeno)

Tri agenta su čitala kod (napadač, server, klijent i tvrdnje), četvrti je proveravao testom. Proboja prijave nema.

- Uređaj koji doda neko ko zna lozinku preživljava promenu lozinke, a to nigde nije pisalo: sada piše na obe kartice.
  Poruka na adresu o novom uređaju **nije** uvedena (granica od 9 dnevno); to je moguća dopuna.
- Brisanje uređaja i nova lozinka preko linka čuvali su red naloga pročitan pre zaključavanja: prijava u međuvremenu
  davala je 500 pri brisanju, odnosno „link nije ispravan" pri resetu, uz uređaje koji ostaju. Sada se čita ponovo.
- Anonimni zahtevi mogli su da istisnu tuđi izazov: sada jedna adresa drži najviše 10 svojih.
- Upit uređaja se nije prekidao kada se ekran napusti, i blokirao je prijavu lozinkom.
- Zatvoren i odbijen upit su bili nemi; obrisan uređaj javljao je „Not Found"; dugmad za brisanje nisu imala nazive za
  čitač ekrana; politika privatnosti nije navodila sve što se čuva; neki klijentski testovi su prolazili i bez koda.

## Merenja vraćanjem

Bez ponovne provere uređaja pod zaključavanjem pri prijavi nije padao nijedan test (reset hvata i bezbednosni pečat, a
brisanje uređaja ga ne menja); dodat je test za brisanje usred prijave i sada pada 1. Bez ponovnog čitanja naloga pri
brisanju uređaja pada 1, pri resetu 1; bez brisanja uređaja pri resetu 3; bez pravila o nepotvrđenoj adresi 1.

## Šta nije provereno

- Ponašanje **pravih** telefona, pregledača i menadžera lozinki: softverski uređaj prati protokol, a ne njih. Posle
  isporuke: dodati telefon, odjaviti se, prijaviti se otiskom, obrisati uređaj, pa probati novu lozinku preko linka.

## Granice

- Promena domena poništava sve ključeve.
- Posle promene adrese telefon uz ključ i dalje prikazuje staru adresu.
- Atestacija uređaja se ne proverava; sinhronizovani ključevi često ne vode brojač potpisa.
- Izazovi su u memoriji (jedan server); restart traži još jedan dodir.
