# Bezbedna isporuka

Šta je u isporuci već podešeno, i šta moraš da uradiš sam pre nego što aplikacija postane
dostupna sa interneta.

Redosled koraka na Hetzner-u, za nov ili postojeći server: [uputstvo](uputstvo-hetzner.md).

## TLS

`docker compose up` diže aplikaciju na čistom HTTP-u. Lokalno je to u redu. Čim je adresa
dostupna nekom drugom, lozinka pri prijavi i svaki JWT putuju u čitljivom obliku — ko god je
na putanji (isti Wi-Fi, kompromitovan ruter, provajder) čita ih i preuzima nalog.

**Zato TLS više nije uputstvo nego dodatni compose fajl:**

```bash
APP_DOMAIN=tvoj-domen.rs TLS_EMAIL=ti@primer.com \
PRIVACY_CONTROLLER_NAME="Ime Prezime" PRIVACY_CONTACT_EMAIL=ti@primer.com \
  docker compose -f docker-compose.yml -f docker-compose.tls.yml up -d
```

Caddy sam pribavlja i obnavlja Let's Encrypt sertifikat, sam preusmerava HTTP na HTTPS i sam
šalje HSTS. Uz njega se pale i `Security__RequireHttps` i `Security__ProxyCount` na API-ju —
sve u istom fajlu, pa nema koraka koji se zaboravlja.

Šta Let's Encrypt traži da bi izdao sertifikat: domen mora da pokazuje na tu mašinu, a
portovi 80 i 443 moraju da budu dostupni sa interneta. Traži se i Docker Compose v2.24 ili
noviji.

**Za domen objavi samo A zapis (IPv4), bez AAAA.** Mreža u compose-u je samo IPv4, pa
aplikacija preko IPv6 ne vidi pravu adresu posetioca, a na toj adresi počiva ograničenje broja
zahteva. Samo uključivanje IPv6 na toj mreži nije dovoljno: API tada ne veruje zaglavljima koja
stižu preko IPv6 i vrti preusmeravanje na samog sebe.

### Isti skup fajlova pri svakoj naredbi

Na serveru u `.env` upiši, uz `APP_DOMAIN` i `TLS_EMAIL`:

```bash
COMPOSE_FILE=docker-compose.yml:docker-compose.tls.yml:docker-compose.backup.yml
```

Bez rezervnih kopija red se završava drugim fajlom. Tada svaka `docker compose` naredba koristi sve navedene fajlove. Bez toga obično `docker compose up -d`
napravi API ponovo **bez** postavki za TLS, dok stari Caddy nastavi da radi, pa se na prvi
pogled ništa ne vidi.

### Nova verzija

Prva naredba važi samo uz rezervne kopije; bez njih je preskoči.

```bash
docker compose run --rm backup backup.sh keep
git pull
docker compose pull db caddy
docker compose build --pull
docker compose up -d
```

`build --pull` osvežava samo imidže koji se prave ovde (API, web i backup); `postgres` i
`caddy` se dobijaju sa `pull`. Prva naredba pravi kopiju baze koja se ne briše sama, da pre nove
verzije, a naročito one sa migracijom, postoji stanje na koje se može vratiti. Kada nova verzija
proradi, obriši je najkasnije za 30 dana (vidi „Politika privatnosti“).

> **Pokrenuto lokalno** (`APP_DOMAIN=localhost`, sertifikat iz Caddy-jevog lokalnog autoriteta) i
> **na pravom domenu** (1. 12. 2026, Let's Encrypt): odgovor nosi `Strict-Transport-Security`, a
> `http://` preusmerava na `https://`. Posle svakog većeg menjanja proveri ista dva ishoda.

HSTS namerno šalje Caddy, a ne nginx: preko čistog HTTP-a ga pregledači ignorišu, a ako se
aplikacija ikada posluži preko HTTP-a posle HTTPS-a, zaključao bi je. Caddy je jedino mesto
koje pouzdano zna da TLS postoji.

### Prelazak sa verzije 16

Compose koristi PostgreSQL 18. Podaci napravljeni verzijom 16 ne rade na njoj: kontejner `db`
tada ne kreće i ispisuje `Error: in 18+, these Docker images are configured to store database
data...`. Podaci ostaju netaknuti. Nova instalacija nema šta da prenosi.

Ako stari podaci ne trebaju, obriši volumen i pokreni sve ponovo:

```bash
docker compose down
docker volume ls --filter name=strengthplanner_pgdata     # ime volumena (više imena: korak 1)
docker volume rm <volumen>                                # trajno briše staru bazu
docker compose up -d --build
```

Ako trebaju, prenose se jednim dumpom. Naredbe se pokreću iz korena repozitorijuma, ovim redom.
`strengthplanner` je podrazumevano ime baze i superkorisnika; ako su u `.env` druga, upiši njih.

1. Zaustavi sve (dva servera ne smeju da rade nad istim podacima) i nađi ime volumena. Ako
   ispiše više imena, pravo piše u `docker compose config`, pod `volumes`:

   ```bash
   docker compose down
   docker volume ls --filter name=strengthplanner_pgdata
   ```
2. Privremeni server verzije 16 nad starim podacima pravi dump. Ako `stara.dump` postoji od
   ranijeg pokušaja, prvo ga obriši.

   ```bash
   docker run -d --name stara-baza -v <volumen>:/var/lib/postgresql/data postgres:16
   docker exec stara-baza sh -c 'until pg_isready -q; do sleep 1; done'
   docker exec stara-baza pg_dump -U strengthplanner -Fc -f /tmp/stara.dump strengthplanner
   docker cp stara-baza:/tmp/stara.dump stara.dump
   docker cp stara.dump stara-baza:/tmp/provera.dump
   docker exec stara-baza pg_restore -f /dev/null /tmp/provera.dump
   ```

   **Dalje idi samo ako nijedna naredba nije ispisala grešku**: sledeći korak briše jedini
   original, a poslednja naredba pročita ceo dump koji je sada na računaru. Zatim ukloni
   privremeni server:

   ```bash
   docker rm -f -v stara-baza
   ```
3. Obriši staru bazu, pa pokreni samo novu. API još ne sme da radi, jer bi napravio tabele:

   ```bash
   docker volume rm <volumen>
   docker compose up -d --wait db
   ```
4. Vrati dump aplikacijskim nalogom:

   ```bash
   docker compose cp stara.dump db:/tmp/stara.dump
   docker compose exec db sh -c 'PGPASSWORD=$APP_DB_PASSWORD pg_restore -h 127.0.0.1 -U $APP_DB_USER -d $POSTGRES_DB --no-owner --no-privileges --single-transaction --exit-on-error /tmp/stara.dump'
   ```
5. Pokreni sve i prijavi se:

   ```bash
   docker compose up -d --build
   ```

Kada proveriš da je sve tu, obriši `stara.dump` i `/tmp/stara.dump` u kontejneru
(`docker compose exec db rm /tmp/stara.dump`): to su kopije ličnih podataka.

## Prijava otiskom ili licem

Uz TLS fajl server dobija `Passkeys__ServerDomain` i `Passkeys__Origins__0` iz `APP_DOMAIN`; ništa dodatno se ne
podešava. Bez TLS fajla funkcija je ugašena. **Promena domena poništava sve sačuvane uređaje** (ključ je vezan za
domen): korisnici se tada prijavljuju lozinkom i dodaju uređaj ponovo.

## Šta je izloženo spolja

Uz TLS portove spolja objavljuje samo Caddy, 80 i 443. `web` (nginx) tada nema nijedan
objavljen port, a API je vezan za petlju. I bez TLS-a je `web` vezan za petlju
(`127.0.0.1:8080`): aplikacija preko čistog HTTP-a otvara se samo sa iste mašine.

**Docker sam piše pravila zaštitnog zida**, pa objavljen port ostaje dostupan i kada ga UFW na
serveru „blokira“. Zato odbrana ne sme da počiva na UFW-u. Na Hetzner-u uz to uključi **Cloud
Firewall** u konzoli (stoji ispred mašine, pa ga Docker ne zaobilazi) i dozvoli ulaz samo na
80, 443 i 22.

`scripts/check-compose.py` proverava razrešenu compose konfiguraciju: šta je objavljeno,
restart politiku, rotaciju zapisa i postavke TLS varijante. Pokreće se u CI-ju, a ručno sa
`python scripts/check-compose.py`.

## Rad bez nadzora

- **Restart.** Svi servisi imaju `restart: unless-stopped`: podižu se posle pada procesa i
  posle restarta servera. Ručno zaustavljen servis ostaje zaustavljen.
- **Zapisi.** Svaki servis čuva najviše tri fajla po 10 MB, pa zapisi ne mogu da napune disk.
- **Nova verzija API-ja.** nginx adresu API kontejnera razrešava dok radi, pa ne mora da se
  restartuje kada se kontejner napravi ponovo. Posle promene adrese ili dužeg prekida API-ja
  oporavak obično traje do petnaestak sekundi, a duže ako ne uspe sama DNS pretraga.

## Šta je već podešeno

### Bezbednosna zaglavlja

`strength-planner-web/security-headers.conf` šalje CSP, `X-Content-Type-Options`,
`X-Frame-Options`, `Referrer-Policy` i `Permissions-Policy`, a `server_tokens off` sakriva
verziju nginx-a.

Zaglavlja se **uključuju u svaki `location` blok**, ne samo u `server`. To nije stilska
odluka: u nginx-u `add_header` iz spoljašnjeg bloka ne važi u `location`-u koji ima svoj
`add_header`. Da su ostala samo u `server` bloku, nestala bi tačno tamo gde su najpotrebnija
— na `index.html` i na skriptama, jer ti blokovi postavljaju `Cache-Control`.

`img-src` dozvoljava i `blob:`: slika profila stiže kroz API uz token, pa se prikazuje kao
`blob:` adresa. nginx uz to prima telo zahteva do 3 MB (`client_max_body_size`), iznad
granice od 2 MB koju za sliku drži sam API.

CSP dozvoljava `'unsafe-inline'` za stilove, jer ih Angular Material ubacuje inline. Za
skripte ga **ne** dozvoljava, a to je deo koji zaista štiti.

Nijedan tuđi izvor nije dozvoljen. Fontovi (Inter, Space Grotesk, Material Icons) dolaze iz
npm paketa i build ih smešta uz ostale fajlove aplikacije, pa pregledač posetioca ne kontaktira
Google niti bilo koga drugog. Spoljni izvor napisan u CSP-u, stranici, šablonu ili stilu hvataju
test `NoThirdPartyResourcesTests` (izvorni fajlovi) i `scripts/check-production-index.py` (izgrađena
stranica i stilovi). Adresu sastavljenu u kodu ne vidi nijedan, ali je CSP u isporuci odbija.

### Keširanje

Fajlovi sa heš-om u imenu se keširaju godinu dana; `index.html` nosi `no-cache`. Bez toga ga
pregledač kešira heuristički, pa korisnik posle nadogradnje ostaje na staroj verziji —
uključujući i staru verziju bezbednosnih ispravki.

### Kontejneri ne rade kao root

API koristi korisnika `app` iz zvaničnog `aspnet` imidža. Frontend koristi
`nginxinc/nginx-unprivileged`, koji radi kao korisnik 101 i sluša na 8080 — zvanični nginx
imidž se pokreće kao root da bi vezao port 80. Oba servisa imaju `no-new-privileges`.

### API nije izložen spolja

Objavljen je na `127.0.0.1:${API_PORT}`, pa se spolja do njega dolazi samo kroz nginx.

To nije kozmetika: ograničenje broja zahteva deli saobraćaj po IP adresi klijenta, koju čita
iz `X-Forwarded-For`. Da je API dostupan direktno, svako bi mogao sam da postavi to zaglavlje
i time zaobiđe ograničenje. Ovako ga postavlja samo nginx.

### Aplikacija se ne povezuje superkorisnikom

`db/init/01-app-role.sh` pravi nalog `APP_DB_USER` sa pravom da čita i piše podatke, ali bez
superkorisničkih prava. Ranije se aplikacija povezivala nalogom iz `POSTGRES_USER`, koji je u
`postgres` imidžu superkorisnik.

Skripte iz `/docker-entrypoint-initdb.d` postgres pokreće **samo pri prvom pravljenju baze**, pa
tada nastaje i ovaj nalog, a tabele od početka pravi on. Instalaciji starijoj od naloga podaci su
na verziji 16 ili starijoj: prenos u novu bazu (vidi „Prelazak sa verzije 16“) pravi nalog i daje
mu vlasništvo nad tabelama.

### Tajne

`.env` je u `.gitignore`; `.env.example` sadrži samo placeholder vrednosti. `appsettings.json`
ima **prazan** `Jwt:Key`. `docker-compose.yml` traži `POSTGRES_PASSWORD`, `APP_DB_PASSWORD` i
`JWT_KEY` kroz `:?` sintaksu, pa se bez njih ni ne pokreće.

API odbija da se pokrene ako je `Jwt:Key` kraći od 32 bajta — u svakom okruženju — i ako van
razvoja liči na placeholder. Napravi pravi ključ:

```bash
openssl rand -base64 48
```

## Politika privatnosti

Stranica `/privacy` otvorena je i bez naloga. Pre puštanja:

1. **Upiši u `.env` `PRIVACY_CONTROLLER_NAME` i `PRIVACY_CONTACT_EMAIL`.** To su ime onoga ko
   odgovara za podatke i adresa za pitanja i zahteve; oboje je javno. TLS varijanta se bez njih ne
   diže. Na adresu mora neko da odgovara: rok za odgovor na zahtev je 30 dana.
2. **Server i Storage Box napravi na lokaciji u Evropskoj uniji** (Falkenstein, Nuremberg ili
   Helsinki). Tekst to navodi; Hetzner ima i lokacije van EU.
3. **Pročitaj ceo tekst.** On opisuje ovu aplikaciju i ovakvu isporuku, ali nije pravni savet. Ako
   promeniš šta se čuva, koliko dugo ili ko to dobija (na primer dodaš analitiku, promeniš
   `JWT_REFRESH_IDLE_MINUTES`, broj kopija ili broj snapshot-ova), izmeni tekst
   (`features/privacy/privacy-page.html`) i datum u `PrivacyPolicy.Version`. Uključivanje pošte tekst
   već pokriva: servis se pojavi kao primalac čim je pošta podešena. Ako je aplikacija tada već imala
   korisnike, obavesti ih o novom primaocu.
4. **Tekst o kopijama prati server.** Sa `docker-compose.backup.yml` (on postavlja
   `Privacy__Backups`) navodi kopije; bez njega kaže da se ne prave. Bez kopija opcija „Backups“ i
   snapshot-ovi servera moraju da budu isključeni i ne smeju da postoje, i ne čuvaj ručne dumpove
   baze. Tačka 5 i vraćanje iz tačke 6 tada ne važe, a skripta za brisanje naloga iz tačke 6 važi i
   dalje.
   Kopije koje su već pravljene isključuješ ovim redom, jer kontejner `backup` nastavlja da radi i kada
   fajl samo izbaciš iz `COMPOSE_FILE`:
   - dok je fajl još u `COMPOSE_FILE`: `docker compose rm -sf backup`;
   - izbaci ga iz `COMPOSE_FILE`, pa `docker compose up -d`;
   - obriši skladište sa kopijama i njegove snapshot-ove.
   Zato na serveru sa kopijama ne pokreći naredbe sa kraćim spiskom `-f` fajlova: API bi se napravio
   ponovo bez oznake, a kopije bi se i dalje pravile. Ako već ima korisnika, posle svake takve promene
   promeni i `PrivacyPolicy.Version` i obavesti ih.
   **Sa kopijama tekst obećava šifrovane kopije iz kojih obrisani podaci nestaju za najviše sedam
   meseci.** Zato:
   - na Storage Box-u drži najviše **7 dnevnih** snapshot-ova;
   - opciju „Backups“ i snapshot-ove samog servera nemoj uključivati: to su nešifrovane slike celog
     diska, sa bazom i sa `.env` u kom je lozinka kopija;
   - stare kopije se brišu samo kada se napravi nova. Ako kopije prestanu da se prave (kvar, ugašen
     server ili baza u kojoj više nema nijednog naloga), obriši ih ručno.
5. **Kopije napravljene sa `backup.sh keep` ne brišu se same**, a tekst obećava da ih brišeš
   najkasnije 30 dana posle nove verzije:

   ```bash
   docker compose run --rm backup restic snapshots --tag keep
   docker compose run --rm backup restic forget <id> --prune
   ```
6. **Posle vraćanja baze iz kopije** obriši bazu `..._before_restore_...` najkasnije za 7 dana i
   ponovo obriši naloge koji su obrisani posle te kopije (vidiš ih poređenjem sa tom bazom, dok
   postoji). Ako je stari server izgubljen, to ne možeš da saznaš iz kopije: tekst zato kaže da se
   takav korisnik javi. Nalog se briše skriptom, koja uklanja i ono što samo brisanje reda naloga
   ostavlja:

   ```bash
   docker compose exec -T db sh -c 'psql -U "$APP_DB_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 -v email="$0"' adresa@primer.rs < deploy/delete-account.sql
   ```
7. **Kopiju podataka** iz baze korisnik preuzima sam, u Podešavanjima. Ako ne može da se prijavi,
   pošalji mu link za novu lozinku ili izvezi redove tog naloga iz baze.
8. **Zapisi servera nisu u tom fajlu**, a tekst kaže da se traže na kontakt adresi:
   - odgovori samo na zahtev poslat sa adrese tog naloga;
   - pitaj za IP adresu i približno vreme i potraži te redove u `docker compose logs web caddy`
     (Caddy beleži samo greške), a po oznaci naloga i u `docker compose logs api`;
   - istu IP adresu može da deli više ljudi (kućni ruter, teretana, fakultet): pošalji samo redove za
     koje je jasno da su njegovi, a za ostale objasni zašto ih ne šalješ;
   - postoji samo ono što rotacija još nije obrisala.

## Pošta

Bez pošte aplikacija radi kao i ranije: lozinka se ne može povratiti, a nalog se ne potvrđuje. Sa
poštom nov nalog potvrđuje adresu linkom, zaboravljena lozinka se postavlja ponovo, a prijavljen korisnik može da
promeni adresu (jedna promena troši tri poruke iz dnevne granice).

1. **Domen.** Poruke moraju da idu sa adrese na tvom domenu. Sa besplatnom adresom (Gmail i slične)
   servisi ne šalju ili poruke završe u neželjenoj pošti.
2. **Nalog kod servisa za poštu** koji nudi SMTP sa STARTTLS-om na portu 587 i kod kog je praćenje
   klikova isključeno, na primer Resend (podaci u SAD) ili Scaleway Transactional Email (u Evropskoj
   uniji); poređenje je u [uputstvu](uputstvo-hetzner.md#9-pošta). Gde servis čuva podatke upiši u
   `MAIL_DATA_LOCATION` (`EU` ili `US`): politika privatnosti piše ono što je tu upisano. Hetzner
   blokira odlazne portove 25 i 465, a 587 je otvoren.
3. **DNS.** Dodaj SPF, DKIM i DMARC zapise koje servis prikaže; za DMARC počni sa `p=none`. U
   postavkama servisa **isključi praćenje klikova i otvaranja**: praćenje klikova prepisuje link i
   predaje servisu token iz njega.
4. U `.env` upiši `MAIL_HOST`, `MAIL_USER`, `MAIL_PASSWORD`, `MAIL_FROM`, `MAIL_PROVIDER_NAME`,
   `MAIL_DATA_LOCATION` i `MAIL_DAILY_LIMIT` (ispod dnevne kvote servisa; podrazumevano 90), pa
   `docker compose run --rm --no-deps api send-test-mail tvoja@adresa.rs`: naredba šalje jednu poruku
   sa istim podešavanjima i ispisuje odgovor servera. Zatim `docker compose up -d`. Napola popunjeno zaustavlja API pri pokretanju, uz poruku šta nedostaje.
   Adresu linkova uz `docker-compose.tls.yml` postavlja domen; bez tog fajla upiši i
   `MAIL_LINK_BASE_URL` (`https://…`, a `http://` samo za `localhost`).
5. **Proveri na svom domenu:** napravi nalog, otvori link iz poruke, pa zatraži novu lozinku. Pogledaj
   i neželjenu poštu; link mora da vodi pravo na tvoj domen. Ovo nijedan test ne može da proveri umesto
   tebe.

Pri pokretanju API zapiše da li i preko čega šalje poštu. Za svaku poruku zapiše da je predata servisu,
ili vrstu poruke, vrstu greške i SMTP kodove, bez adrese i linka: `docker compose logs api`. Zahtevi koji čekaju slanje gube se pri ponovnom pokretanju, i korisnik ih
ponavlja.

Ključevi kojima su zaštićeni linkovi stoje u volumenu `strengthplanner_keys` i **namerno nisu u
rezervnim kopijama**. Ako se izgube, prestaju da važe samo poslati linkovi (najviše dan stari). Posle
vraćanja baze iz kopije, već iskorišćen link za lozinku mlađi od sat vremena može ponovo da prođe.

## Rezervne kopije

`docker-compose.backup.yml` dodaje servis `backup`. Svake noći pravi dump baze, šifruje ga i
šalje van servera alatom [restic](https://restic.net), čuva 14 dnevnih, 8 nedeljnih i 6
mesečnih kopija, a jednom nedeljno poslednju probno vrati u privremenu bazu.

### Podešavanje sa Hetzner Storage Box-om

1. U Hetzner konzoli napravi Storage Box i u „Change settings“ uključi **SSH support**.
2. Na serveru, iz korena repozitorijuma, napravi ključ i upiši ga na Storage Box:

   ```bash
   mkdir -p secrets/backup-ssh && chmod 700 secrets secrets/backup-ssh
   ssh-keygen -t ed25519 -N '' -f secrets/backup-ssh/id_ed25519
   cat secrets/backup-ssh/id_ed25519.pub | ssh -p23 uXXXXXX@uXXXXXX.your-storagebox.de install-ssh-key
   ssh-keyscan -p 23 -t ed25519 uXXXXXX.your-storagebox.de > secrets/backup-ssh/known_hosts
   ```

   `ssh-keyscan` veruje onome što prvi put dobije. Pre nego što mu poveruješ, uporedi otisak
   (`ssh-keygen -lf secrets/backup-ssh/known_hosts`) sa onim koji isti Storage Box pokaže tvom
   računaru, sa druge mreže.
3. Napravi fajl `secrets/backup-ssh/config`:

   ```
   Host storagebox
     HostName uXXXXXX.your-storagebox.de
     Port 23
     User uXXXXXX
     IdentityFile ~/.ssh/id_ed25519
     ConnectTimeout 30
     ServerAliveInterval 60
     ServerAliveCountMax 3
   ```
4. U `.env` upiši `RESTIC_PASSWORD`, ostavi `RESTIC_REPOSITORY=sftp:storagebox:strengthplanner`
   i dopuni red `COMPOSE_FILE` fajlom `docker-compose.backup.yml`.
5. `docker compose up -d --build`, pa `docker compose logs backup`. Na novoj instalaciji piše
   „Baza još nema nijedan nalog“. Kada napraviš svoj nalog, ne čekaj noć:

   ```bash
   docker compose run --rm backup backup.sh
   docker compose run --rm backup verify.sh
   ```

   Treba da pišu „Kopija je sačuvana“ i „Proba vraćanja uspela“.

U jedno skladište piše samo jedan server. Skripte pre svakog posla uklanjaju katance koje je
ostavio prekinut posao, pa drugi server ili tvoj računar ne smeju da menjaju skladište dok
ovaj radi.

Umesto Storage Box-a može svako restic skladište; za S3 se upiše `RESTIC_REPOSITORY=s3:...` i
dva `AWS_` ključa.

### Šta čuvaš sam

Kopija sadrži bazu: naloge, planove, treninge i slike profila. **Ne sadrži** `.env`. Prepiši
ceo `.env` u menadžer lozinki, a naročito `RESTIC_PASSWORD`: bez nje kopije ne može da pročita
niko, pa ni ti. SSH ključ se na novom serveru napravi ponovo, a TLS sertifikat Caddy sam
pribavi.

Na Storage Box-u uz to uključi automatske **snapshot-ove**, dnevne i najviše 7: njima se upravlja
iz Hetzner konzole, pa su dodatna zaštita ako neko sa servera obriše kopije. Više od toga bi obrisane
podatke čuvalo duže nego što politika privatnosti kaže.

### Nadzor

`docker compose ps` prikazuje `backup` kao *unhealthy* ako poslednja uspešna kopija ima više
od 26 sati ili je poslednja proba vraćanja pala. To niko neće primetiti ako ne gleda, pa u
`BACKUP_PING_URL` upiši adresu nekog nadzora koji javlja kada javljanje izostane (na primer
Healthchecks.io). Poziva se bez ikakvih podataka, posle uspešne kopije ili probe vraćanja i
samo dok je servis zdrav; na instalaciji bez ijednog naloga javlja se i bez kopije.
Posao koji traje duže od `BACKUP_TIMEOUT` (3 sata) prekida se i ponavlja.

Sam sajt nadzire servis spolja: `GET /api/health` (anoniman, ograničen na 30 u minuti po adresi) odgovara `200` dok
sajt i baza rade i `503` ako baza nije dostupna, a ne vraća razlog. Postupak za UptimeRobot je u [uputstvu](uputstvo-hetzner.md),
korak 15. Ovo ne zamenjuje nadzor kopija i obrnuto.

### Svakodnevne naredbe

```bash
docker compose run --rm backup restic snapshots   # spisak kopija
docker compose run --rm backup backup.sh          # kopija odmah
docker compose run --rm backup backup.sh keep     # ne briše se sama: obriši je za 30 dana
docker compose run --rm backup verify.sh          # proba vraćanja odmah
```

### Vraćanje

**Na novom serveru redosled je bitan: aplikacija se pokreće tek posle vraćanja.**

1. Postavi repozitorijum i `.env` sa **istim** `RESTIC_REPOSITORY` i `RESTIC_PASSWORD`, pa
   ponovi korake 2 i 3 iz podešavanja (nov SSH ključ). Korak 5 preskoči.
2. Pokreni samo bazu i pogledaj kopije:

   ```bash
   docker compose build
   docker compose up -d db
   docker compose run --rm backup restic snapshots
   ```
3. Izaberi kopiju po datumu i veličini i vrati je:

   ```bash
   docker compose run --rm backup restore.sh <id>
   ```
4. `docker compose up -d`

Na serveru koji već radi prvo zaustavi aplikaciju i raspored, pa nastavi od koraka 2:

```bash
docker compose stop api web backup
```

- Vraća se stanje iz trenutka kopije; sve posle nje se gubi, a **svi se prijavljuju ponovo**.
- Dotadašnja baza se ne briše, nego dobija ime `..._before_restore_<vreme>`. Kad proveriš da je
  sve u redu, a najkasnije za 7 dana: `docker compose exec db dropdb -U strengthplanner <ime>`.
- Vraćanje se odbija dok API odgovara ili postoji veza na bazu (na primer otvoren `psql`). Veze
  koje se zatvore u roku od 10 sekundi sačeka, a automatsko čišćenje baze ga ne zaustavlja.
- Na novom serveru, pre vraćanja, servis namerno **ne** pravi kopiju prazne baze, da ne bi
  potisnuo pravu. Ako se aplikacija ipak pokrene pre vraćanja i neko se registruje, ta baza
  može postati poslednja kopija: zato se kopija bira po datumu, a ne uzima naslepo poslednja.
- Za vraćanje i probu vraćanja treba slobodnog prostora na disku za još jednu bazu i njen dump.

Servis `backup` ima i superkorisnički nalog baze, jer probno i pravo vraćanje prave i
preimenuju baze. Sadržaj kopije ipak upisuje aplikacijski nalog, a superkorisnik izvršava samo
naredbe zapisane u skriptama. Servis ne objavljuje nijedan port.

Ceo ciklus proverava `scripts/test-backup.py` (i CI), sa probnim SSH serverom umesto Storage
Box-a.

## Šta ostaje na tebi

- **Nadogradnja osnovnih imidža.** Povremeno prođi kroz korake iz odeljka „Nova verzija“, pa
  proveri da li su verzije u compose fajlovima i Dockerfile-ovima još podržane: oznaka verzije
  koju proizvođač više ne održava ne donosi nove ispravke. Nova glavna verzija baze (19) nije
  obična nadogradnja: podaci se prenose dumpom, kao pri „Prelasku sa verzije 16“.
- **Migracije se izvršavaju pri svakom startu API-ja.** Zgodno za demo. Za pravu produkciju je
  uobičajeno razdvojiti korak migracije od pokretanja aplikacije, da nadogradnja ne bi menjala
  šemu u trenutku kad se dižu instance.
- **Pre prve prave isporuke pokreni migracije nad kopijom stvarne baze.** Probni sklop u testovima je SQLite i ne
  može da izvrši migraciju koja je pisana kao SQL nad PostgreSQL-om (poslednja takva je `SplitBackHeads`, koja
  prevodi naučene granice leđa na dve grupe). Uzmi `pg_dump`, vrati ga u zasebnu bazu, primeni migracije i uporedi
  broj redova i naučene granice pre i posle; tek onda u pravu bazu. Razvojna baza je do sada bila jedina na kojoj su
  takve migracije izvršene. Kad uporediš, obriši i dump i probnu bazu: to su kopije ličnih podataka koje nijedno
  pravilo čuvanja ne briše.

## Poznata ograničenja

- **Pogrešne lozinke se broje po paru (nalog, adresa), u memoriji.** Šta to znači i šta ne pokriva: `docs/security.md`,
  „Šta ostaje otvoreno“.
- **Bez podešene pošte** nema potvrde adrese ni oporavka lozinke, a registracija zauzete adrese
  odgovara greškom (vidi „Pošta“).
- **Ograničenje broja zahteva deli budžet po IP adresi.** Više korisnika iza istog NAT-a
  (kućni ruter, teretana, fakultet) deli 20 zahteva u minutu na prijavi, promeni lozinke, potvrdi
  adrese i novoj lozinci, 5 na sat na registraciji, 5 u 15 minuta na zahtevima za poruku i 60 u
  minutu na obnavljanju prijave i odjavi. Za prijavu je to
  prihvatljivo; ako postane smetnja, sve granice po adresi su na jednom mestu u `Program.cs`.
- **Tokeni stoje u `localStorage`.** Uobičajen kompromis za SPA — kolačić sa `httpOnly` bi tražio
  zaštitu od CSRF-a. CSP je ono što ovde nosi odbranu.
- **Odjava bez mreže** odjavljuje uređaj; prijava na serveru tada ističe sama, posle 75 minuta.
  „Odjavi me svuda" postoji samo kao promena lozinke.
