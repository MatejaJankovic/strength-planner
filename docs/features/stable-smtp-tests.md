# Stabilniji testovi pošte, i garancija da nijedan ne šalje pravu poruku

## Problem

Testovi koji šalju na lažni SMTP server (`FakeSmtpServer`) povremeno su padali na CI-ju sa istekom od 30 s, a lokalno
gotovo nikad. Transkript koji je #160 dodao pokazao je šta se desilo: `accepted | greeted | client closed`, dakle server
je primio vezu i poslao pozdrav, a klijent ga nije pročitao u roku. To je ponašanje veze, ne rasporeda poruke koji
testovi proveravaju. Uzrok nije utvrđen.

Uz to je postavljeno pitanje troška: pošta ima malu dnevnu granicu (vlasnik drži `MAIL_DAILY_LIMIT` na 9), pa nijedan test
ne sme da potroši pravu poruku.

## Rešenje

- **Ponavljanje samo isteka.** `SmtpAttempts.RunAsync` (u `tests/.../Testing/`) pravi nov server po pokušaju, do tri puta,
  sa rokom od 10 s, i ponavlja **samo `TimeoutException`**. Ishod koji je test tražio (na primer `SmtpCommandException`
  za odbijenog pošiljaoca) vraća se kakav jeste, a isteci u sva tri pokušaja obaraju test sa transkriptima svih pokušaja.
  Koriste ga `MailLayoutTests.OverSmtp_...` (zamenjena ručna petlja) i tri testa u `MailDeliveryTests` koji očekuju
  uspeh ili određeno odbijanje. Test o serveru koji prestaje da odgovara (`AServerThatStopsAnswering_...`) ga ne koristi:
  istek je tamo tema testa.
- **Jedan sertifikat po procesu.** `FakeSmtpServer` je pravio RSA-2048 ključ za svaki server, dok su testovi svih klasa
  tekli uporedo. Sada je jedan, i `Dispose` ga ne uništava. Ključ se pravi u konstruktoru prvog servera, pre nego što
  slušalac postoji, a ne tek kad klijent već čeka odgovor na STARTTLS. Ovo je hipoteza o uzroku, ne dokaz: smanjuje
  posao, ne tvrdi da je to bio razlog.
- **Čuvar** (`NoRealMailInTestsTests`): čita izvore testova i pada ako neki navede host koji nije ova mašina
  (`127.0.0.1`, `localhost`) ili izmišljeno ime (`*.example.test`), ime pravog servisa za poštu (Scaleway, Resend, Brevo,
  Mailjet, SendGrid, Mailgun, Amazon SES) ili čita mesta gde se čuvaju prava podešavanja (`AddUserSecrets`, `MAIL_HOST`,
  `Mail__Host`...).

## Šta je pitanje o granici od 9 poruka dobilo kao odgovor

Nijedan automatski test nije slao pravu poruku ni pre ovoga: svi su koristili server na `127.0.0.1` ili spisak koji beleži
šta bi bilo poslato (`RecordingMailSender`), a dnevna granica (`AccountMailThrottle`) je u memoriji i proverava se lažnim
satom. Čuvar sada to drži u kodu. Jedini put do prave poruke sa računara je naredba `send-test-mail` ili pokretanje API-ja
sa popunjenim `MAIL_*`; CI nema te vrednosti.

## Provera

- Sva tri nova testa čuvara prolaze; sa izmišljenim `Host = "smtp.tem.scaleway.com"` u jednom testu padaju 2 od 3.
  (Merenje je za dlaku zabeležilo i jednu zamku: posle vraćanja izvora, `--no-build` je pustio stari binarni kod sa tim
  hostom i test je pao sa „actively refused". Posle gradnje sve prolazi.)
- Ceo server tri puta zaredom: 2157 testova prolazi svaki put.

## Poznata ograničenja

- Uzrok zaglavljenog klijenta nije dokazan; ako se pad vrati, transkripti u poruci greške kažu na kojoj je strani.
- Čuvar pada i kad ne nađe izvore testova (inače bi druga dva prolazila nad praznom listom).
- Čuvar čita tekst izvora, ne ponašanje: host sastavljen u kodu (`"smtp." + naziv`) ne bi uhvatio. Hvata slučajne i
  očigledne greške, ne nameru.
