# Izgled poruka o nalogu

Poruke o nalogu (potvrda adrese, nova lozinka, obaveštenje o promeni lozinke, nalog već postoji) bile su
samo običan tekst, sa linkom kao golom adresom. Sada imaju izgled prilagođen Gmail-u: zaglavlje sa
logom, dugme umesto linka i tekst ispod njega.

## Šta se promenilo

- Svaka poruka ide u dve verzije, tekstualna i HTML, pa klijent koji ne prikazuje HTML i dalje dobija
  čitljivu poruku sa linkom. Tekst je skraćen na tri mesta da stoji uz dugme kao i uz golu adresu (na
  primer „u roku od 24 sata“ umesto „na ovom linku ... (link važi 24 sata)“).
- Obe verzije prave se iz istih delova (`MailContent`: pasus ili dugme). Razlika je samo u izgledu:
  zaglavlje, napis „Vodi na ...“ i napomena u podnožju postoje samo u HTML-u.
- Dugme je veza u ćeliji tabele sa bojom pozadine, što Gmail prikazuje i kada ne primeni stil veze. Ispod
  njega piše na koji domen vodi, da ko sumnja u poruku vidi da to nije tuđ sajt. Napis dolazi iz
  podešene adrese, ne iz onoga što servis za poštu uradi sa linkom: zato probna poruka ispisuje i punu
  adresu pod dugmetom, da se uporedi sa onim kuda dugme zaista vodi.
- Logo je u samoj poruci (`cid:`), pa se ništa ne učitava sa spoljašnje adrese. Nema skripte, spoljašnjeg
  stila ni sličice za praćenje; test to proverava.
- Sav stil je u samim elementima, jer Gmail odbacuje blok stila. Raspored je tabelama, širina najviše 600
  piksela, a na telefonu se steže.
- Ime aplikacije je na jednom mestu (`MailBranding.AppName`) za sve poruke.
- `send-test-mail` šalje poruku istog izgleda, pa se na njoj vidi kako će sve izgledati u pravom
  sandučetu.

## Šta nije moguće

Slika pošiljaoca pored imena u Gmail-u ne može da se postavi iz poruke. Gmail je prikazuje preko posebne
usluge (BIMI), koja traži strogu DMARC politiku i obično plaćen sertifikat. Logo je zato u zaglavlju
poruke.

## Provera

- Poruke svih vrsta napravljene su pravim tokom (registracija, zaboravljena lozinka, nova lozinka,
  ponovna registracija) i otvorene u pregledaču, na računaru i u širini telefona, bez prelivanja.
- Izgled u pravom Gmail-u, uključujući tamni režim, nije proveren: proveri ga probnom porukom posle
  puštanja.
- Testovi: ista adresa i isti pasusi u tekstu i u HTML-u (uz `&amp;`), kodiranje teksta, ništa
  spoljašnje, sav stil u elementima, dva dela poruke sa logom, a preko lažnog SMTP servera stižu duga
  adresa i slova jezika.

## Šta je našao pregled

- Napis „Vodi na ...“ ne zna šta servis uradi sa linkom, pa probna poruka sada ispisuje punu adresu
  koja se poredi sa dugmetom.
- Test je prolazio i kada bi HTML izgubio većinu pasusa; sada poredi tekst pasus po pasus.
- Tri rečenice izgubile su reč „link“ i ostale bez onoga na šta se „važi“ odnosi; rečene su sa „u roku
  od“.
- Dokument je tvrdio da je tekst isti kao ranije, a skraćen je na tri mesta.
