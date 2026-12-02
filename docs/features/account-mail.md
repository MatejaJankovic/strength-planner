# Pošta za nalog: potvrda adrese i nova lozinka

Aplikacija nije slala poštu, pa se zaboravljena lozinka nije mogla povratiti, a adresa se nije
potvrđivala. Odluke vlasnika: opšti SMTP (servis se bira kasnije), biblioteka MailKit, aplikacija radi
i bez pošte, i potvrda adrese pri registraciji.

## Kako radi

- **Bez pošte** (prazan `MAIL_HOST`) sve je kao ranije: nema linka „Zaboravljena lozinka?“ i nalog se
  koristi odmah. Napola popunjena podešavanja zaustavljaju API.
- **Registracija** odgovara „Proveri poštu“; prijava radi tek posle potvrde. Zauzeta adresa dobija isti
  odgovor, a njen vlasnik poruku. Nepotvrđen nalog se briše 7 dana posle registracije.
- **Potvrda** traži link i lozinku, pa prijavljuje i vodi na unos maksimuma.
- **Zaboravljena lozinka**: link važi 1 sat, radi jednom, odjavljuje sve uređaje i javlja se
  obaveštenje. Reset potvrđuje i adresu.
- **Nalozi od ranije** (i oni napravljeni dok pošta nije radila) ne potvrđuju ništa: kolona
  `EmailConfirmationRequestedAtUtc` je prazna.

Poruke šalje pozadinski posao iz reda u memoriji, po četiri odjednom, do tri pokušaja (konačno odbijanje
servera se ne ponavlja). Red se gubi pri restartu; korisnik zahtev ponavlja.

## Šta je našao pregled

- Registracija pa prijava otkrivala je da li je adresa bila slobodna (poseban odgovor za nepotvrđen
  nalog). Sada je odgovor isti kao za pogrešnu lozinku.
- Nalog korišćen dok je pošta bila isključena brisan je sa treninzima kada se pošta vrati.
- Ko registruje tuđu adresu mogao je da dobije da njen vlasnik dugmetom uključi tuđu lozinku; potvrda
  sada traži lozinku.
- Nekoliko naloga moglo je da potroši dnevni zbir poruka za sve; deo je sada rezervisan.
- Istovremena registracija iste adrese davala je grešku 500.
- Poruka koja ne prolazi zadržavala je sve ostale, a ekran je tvrdio da poruka stiže i kada je
  odbačena zbog razmaka.

Bezbednosne odluke: `docs/security.md`, „Pošta“. Podešavanje na serveru:
`docs/deployment-security.md`, „Pošta“.

## Provera

- Servisni testovi sa pravim Identity davaocima tokena nad SQLite-om; slanje je zamenjeno spiskom.
- Test da bez STARTTLS-a ne odlaze ni lozinka ni poruka, uz lažni SMTP server.
- U pregledaču, sa porukama upisanim u folder (`Mail:PickupDirectory`, samo u razvoju): registracija,
  potvrda, prva prijava, nova lozinka, brisanje naloga.
- Provera u pregledaču je našla da potvrda ne radi: link nosi ID bez crtica, a server ga je primao
  samo kao Guid. Testovi su prosleđivali Guid, pa to nisu videli; sada šalju tekst iz linka.

## Šta nije urađeno

- Pravo slanje je probano 1. 12. 2026 preko Scaleway-a (potvrda adrese, nova lozinka, Gmail sanduče, link
  nepromenjen). Nije probano sa drugim servisom ni sa drugim primaocem od Gmail-a.
- Promena adrese je dodata kasnije: [email-change.md](email-change.md).
- Pogrešno otkucana adresa pri registraciji: nalog ostaje nepotvrđen i briše se posle 7 dana.
