# Pošta za nalog: potvrda adrese i nova lozinka

Aplikacija nije slala poštu, pa se zaboravljena lozinka nije mogla povratiti, a adresa se nije
potvrđivala. Odluke vlasnika: opšti SMTP (servis se bira kasnije), biblioteka MailKit, aplikacija radi
i bez pošte, i potvrda adrese pri registraciji.

## Kako radi

- **Bez pošte** (prazan `MAIL_HOST`) sve je kao ranije: nema linka „Zaboravljena lozinka?“ i nalog se
  koristi odmah. Napola popunjena podešavanja zaustavljaju API.
- **Registracija** odgovara „Proveri poštu“; prijava radi tek posle potvrde. Zauzeta adresa dobija isti
  odgovor, a njen vlasnik poruku. Nepotvrđen nalog se briše posle 7 dana.
- **Zaboravljena lozinka**: link važi 1 sat, radi jednom, odjavljuje sve uređaje i javlja se
  obaveštenje. Reset potvrđuje i adresu.
- **Nalozi od ranije** (i oni napravljeni dok pošta nije radila) ne potvrđuju ništa: kolona
  `EmailConfirmationRequestedAtUtc` je prazna.

Poruke šalje pozadinski posao iz reda u memoriji, do tri pokušaja. Red se gubi pri restartu; korisnik
zahtev ponavlja.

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

- Pravo slanje preko servisa za poštu nije probano: traži domen i nalog. Posle puštanja proveriti
  ručno (isporuka u poštansko sanduče, SPF, DKIM, DMARC).
- Nema promene email adrese.
- Pogrešno otkucana adresa pri registraciji: nalog ostaje nepotvrđen i briše se posle 7 dana.
