# Pošta spremna za pravi servis

Potvrda adrese i nova lozinka postoje od [#138](account-mail.md), ali nikada nisu slate preko pravog
servisa. Pre puštanja na server vlasnik je razmatrao Resend i Brevo; ova izmena proverava ta dva
servisa i popravlja ono što bi prvo puklo.

## Resend ili Brevo

Provereno na stranicama servisa 1. decembra 2026, uz drugu proveru koja je pokušala da te tvrdnje
obori.

| | Resend | Brevo |
|---|---|---|
| Praćenje klikova | isključeno dok se samo ne uključi | uključeno; na besplatnom planu se ne isključuje, samo anonimizuje |
| Gde čuva podatke | SAD, i kada se šalje iz Irske | Evropska unija (uz moguće prenose van nje) |
| Besplatno | 100 dnevno, 3000 mesečno, bez kartice | 300 dnevno, poruke nose Brevo oznaku |
| Pre prvog slanja | potvrđen domen | potvrđen domen i ručno odobrenje preko podrške |
| Uslovi | bez ograničenja na firme | isključuju neprofesionalnu upotrebu (tačka 1.3) |

Brevo otpada zbog uslova i praćenja klikova: link za novu lozinku prošao bi kroz njihovo
preusmeravanje. Resend odgovara, uz cenu da podaci stoje u SAD, pa to mora da piše u politici
privatnosti. Alternativa u Evropskoj uniji ostaje Scaleway.

## Šta se promenilo

- **Dnevna granica** (`MAIL_DAILY_LIMIT`, podrazumevano 90) umesto stalnih 200: besplatan plan od 100
  dnevno odbio bi poruke pre nego što aplikacija išta zadrži. Rezerva za nove primaoce je četvrtina
  granice, a obaveštenja o promeni lozinke sada ulaze u zbir.
- **Gde su podaci** (`MAIL_DATA_LOCATION`, `EU` ili `US`) je obavezno uz SMTP. Politika privatnosti
  piše „u Evropskoj uniji“ samo za `EU`; za `US` ima poseban pasus o prenosu. Verzija politike je
  2026-12-01.
- **Probna poruka:** `docker compose run --rm --no-deps api send-test-mail adresa` šalje jednu poruku
  sa podešavanjima servera i ispisuje odgovor. Link u njoj ima oblik pravog, da se vidi da li ga
  servis prepisuje.
- **Zapisi** o neuspehu nose SMTP kodove (na primer `550 SenderNotAccepted`), a uspeh se beleži. Adresa i
  tekst servera i dalje ne ulaze. Pri pokretanju piše preko čega se šalje.
- **Odbijen pošiljalac** (pogrešno podešen domen) ne troši korisnikovo ograničenje.
- Portovi 465 i 2465 zaustavljaju pokretanje, `Message-Id` nosi domen pošiljaoca, a stranica za
  potvrdu kaže kako se dobija nov link kada stari istekne.

## Provera

- Prvi put je proverena cela SMTP razmena: lažni server sa STARTTLS-om prima poruku, a link duži od
  reda pošte stiže ceo.
- Za svako novo pravilo vraćeno je staro ponašanje i test je pao.
- Dva predloga iz revizije koda nisu preživela merenje. Dodat je bio rok za celo slanje i hvatanje
  greške pri pozdravu (`QUIT`), na pretpostavci da MailKit-ov vremenski limit ne važi za asinhrono
  čitanje. Kada su oba vraćena, testovi su ostali zeleni, a server koji ućuti na `EHLO`, `AUTH`,
  `MAIL` ili `QUIT` ponašao se isto sa njima i bez njih. Zato su uklonjeni, a testovi čuvaju to
  ponašanje biblioteke.
- Prvi lažni server nije mogao da odgovori testu koji se spajao na `localhost`: ime se prvo razreši na
  `::1`, pa je test čekao vezu zauvek.

## Šta nije urađeno

- Slanje preko pravog servisa i dalje traži domen, nalog i ključ; proverava se naredbom iznad.
- Nije poznato koji SMTP kod Resend vraća kada se potroši kvota, ni šta radi sa linkom u poruci čistog
  teksta kada je praćenje uključeno.
- Da li je prenos u SAD u redu po Zakonu o zaštiti podataka o ličnosti procenjuje rukovalac.
