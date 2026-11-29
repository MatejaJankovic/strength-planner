# Od Hetzner servera do aplikacije na internetu

Redosled koraka za postavljanje na Hetzner. Zašto su postavke takve piše u
[Bezbedna isporuka](deployment-security.md); ovde je samo šta se klikće i kuca, tim redom.

Nazivi dugmadi i planova provereni su 29. 11. 2026. na zvaničnim stranama, ali **nijedan korak
ovde nije isproban na pravom serveru**. Hetzner menja konzolu, pa naziv na ekranu može da se
razlikuje.

Komande u blokovima `powershell` pokreću se na tvom računaru, a u blokovima `bash` na serveru.
`ADRESA_SERVERA` zameni IPv4 adresom svog servera.

Uputstvo pokriva dva početka: **nov server** koji tek praviš i **postojeći, prazan server** do kog
si dobio root pristup. Koraci koji važe samo za jedan od njih to i kažu.

## 0. Šta ti treba

- domen ili poddomen (sopstveni, ili dobijen od vlasnika domena),
- Hetzner nalog sa projektom, ili poziv u tuđ projekat (uz postojeći server i root pristup),
- platna kartica za servis za poštu,
- menadžer lozinki.

## 1. Pristup projektu

Ako projekat pripada drugoj osobi, vlasnik u [Hetzner konzoli](https://console.hetzner.com)
otvara projekat, pa **Security → Members → Add Member**, upisuje tvoju adresu i bira ulogu. Ti
prihvataš poziv iz poruke. Ne moraš da budeš Hetzner kupac: dovoljan je nalog sa adresom i
lozinkom. Uključi dvofaktorsku prijavu.

| Uloga | Šta ti treba |
|---|---|
| **Member** | server, zaštitni zid i Storage Box; DNS zonu ne može da napravi |
| **Admin** | sve to i DNS zone u Hetzner-u, uz upravljanje članovima |
| **Restricted** | nije dovoljna: ne može da napravi server |

Pre nego što nastavite, dogovorite sledeće:

- **Računi idu vlasniku projekta**, za sve u projektu. Server se naplaćuje dok postoji, i kada
  je ugašen.
- **Vlasnik ima tehnički pristup podacima**: iz konzole može da resetuje root lozinku, pokrene
  server u rescue režimu ili napravi snapshot diska. Tekst politike privatnosti navodi tebe kao
  odgovornog za podatke i Hetzner kao mesto čuvanja.
- **Ugovor o obradi podataka (DPA)** sa Hetzner-om zaključuje onaj čiji je nalog, na
  <https://accounts.hetzner.com/account/dpa>. Proverite da li postoji i da li obuhvata podatke
  korisnika aplikacije. Ovo nije pravni savet.
- Poseban projekat samo za ovu aplikaciju drži je odvojeno od ostalog (preporuka, nije uslov).

Uputstvo pretpostavlja **server samo za ovu aplikaciju**, nov ili postojeći na kom ništa drugo ne
radi. Ako na njemu nešto već sluša na portovima 80 ili 443, Caddy ne može da se pokrene.

## 2. SSH ključ na tvom računaru

```powershell
ssh-keygen -t ed25519
```

Prihvati ponuđenu putanju (ako fajl već postoji, nemoj ga prepisati) i zadaj lozinku ključa.
Javni deo ispisuje:

```powershell
Get-Content $env:USERPROFILE\.ssh\id_ed25519.pub
```

Fajl bez `.pub` se nikome ne šalje.

- **Nov server:** u konzoli **Security → SSH Keys → Add SSH Key** nalepi taj jedan red. Ključ mora
  da postoji **pre** pravljenja servera, jer ga konzola posle ne dodaje.
- **Postojeći server:** konzola ovde ne pomaže; ključ dodaješ sam, u koraku 5.

## 3. Zaštitni zid

**Nov server:** **Firewalls → Create Firewall**.

**Postojeći server:** pre bilo kakve izmene proveri sledeće i dogovori se sa vlasnikom.

- Na zidu, pod **Resources**, sme da stoji **samo ovaj server**, bez izbora po oznakama (label
  selector). Zid koji štiti još nešto ne menjaj: skini sa njega ovaj server i napravi poseban.
- Na strani servera, pod **Firewalls**, ne sme da bude još neki zid, jer se pravila svih
  primenjenih zidova sabiraju.
- Prepiši zatečena pravila, da bi mogao da ih vratiš.
- Ako server nema zid, napravi nov i primeni ga na njega.

Ulazna pravila (Inbound), sva tri sa bilo koje IPv4 i IPv6 adrese, i nijedno drugo:

| Protokol | Port | Za šta |
|---|---|---|
| TCP | 22 | SSH |
| TCP | 80 | izdavanje sertifikata i preusmeravanje na HTTPS |
| TCP | 443 | aplikacija |

Izlazna pravila (Outbound) **ne dodaj**: dok ih nema, sav izlazni saobraćaj je dozvoljen. Ako ih
postojeći zid ima, moraju da propuštaju bar TCP 80, 443, 587 (pošta) i 23 (Storage Box), DNS (TCP
i UDP 53) i tačno vreme (UDP 123), pa ih je najjednostavnije ukloniti. SSH možeš da ograničiš na
svoju adresu, ali kad se ona promeni, pravilo moraš da ispraviš u konzoli.

## 4. Server

### Postojeći server

Na strani servera u konzoli proveri:

- **Location** je u Evropskoj uniji (Falkenstein, Nuremberg ili Helsinki), a tip je x86 sa bar
  4 GB memorije.
- **Backups** su isključeni (dugme kaže **Enable**), a posle postavljanja aplikacije ne pravi
  snapshot-ove. To su nešifrovane slike diska sa bazom i sa `.env`. Ako su Backups uključeni,
  **nemoj ih sam gasiti**: gašenje odmah i trajno briše sve postojeće kopije servera. Odluku
  donosi vlasnik, koji pre toga može da sačuva potrebnu kopiju kao snapshot.
- Vlasnik potvrđuje da na serveru ništa ne radi i da smeš da menjaš prijavu i zaštitni zid.

Zapiši IPv4 adresu i pređi na korak 5.

### Nov server

**Servers → Add server**:

- **Location:** Falkenstein, Nuremberg ili Helsinki. Politika privatnosti obećava Evropsku uniju.
- **Image:** Ubuntu 24.04 (LTS).
- **Type:** x86 sa 4 GB memorije, na primer CX23 ili CPX22. Ne ARM (CAX): nije isproban. Koji se
  plan trenutno može poručiti i koliko košta vidi se tek u konzoli. 4 GB je procena: gradnja na
  serveru nije merena.
- **Networking:** javni IPv4 i IPv6 mogu da ostanu.
- **SSH keys:** štikliraj svoj.
- **Firewalls:** izaberi onaj iz koraka 3.
- **Backups:** **ne uključuj**, i ne pravi snapshot-ove servera. To su nešifrovane slike diska sa
  bazom i sa `.env`, a politika privatnosti kaže da su kopije šifrovane.

Zapiši IPv4 adresu servera.

## 5. Prvo povezivanje

```powershell
ssh root@ADRESA_SERVERA
```

Pri prvom povezivanju ssh prikaže otisak ključa servera i pita da li da nastavi. Ako znaš root
lozinku, uporedi otisak pre nego što odgovoriš `yes`: u konzoli otvori server, klikni na dugme
`>_` (konzola u pregledaču), prijavi se i pokreni
`ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub`.

### Postojeći server sa root lozinkom

Lozinku ukucaj sam kada je ssh zatraži; ne šalji je porukom i ne upisuj je u fajl. Root prozor u
kom radiš ne zatvaraj dok ne završiš ceo korak 5.

**Prvo samo pogledaj šta je na serveru.** Ništa od ovoga ne menja sistem:

```bash
head -3 /etc/os-release; nproc; free -h; df -h /; swapon --show
ss -tlnp
command -v docker && docker ps -a && docker volume ls
ls /home; id deploy
ssh-keygen -lf /root/.ssh/authorized_keys
sshd -T | grep -iE '^(passwordauthentication|permitrootlogin|kbdinteractiveauthentication|pubkeyauthentication|authorizedkeysfile)'
ufw status
crontab -l
systemctl list-units --type=service --state=running --no-pager
```

Poruka da neka naredba ili fajl ne postoji je u redu. Stani i pitaj vlasnika ako:

- sistem nije Ubuntu 22.04 ili noviji,
- nešto sluša na portu 80 ili 443, ili postoje kontejneri ili volumeni,
- nalog `deploy` već postoji (`id deploy` ga ispisuje),
- `pubkeyauthentication` nije `yes`, ili `authorizedkeysfile` ne sadrži `.ssh/authorized_keys`.

**Ključevi koji već postoje daju root pristup.** Pokaži vlasniku ispis `ssh-keygen -lf`. Ključ
koji ne prepoznaje ukloni, uz njegovu saglasnost, iz `/root/.ssh/authorized_keys`.

Zatim dodaj svoj ključ. Na računaru, u drugom prozoru:

```powershell
scp $env:USERPROFILE\.ssh\id_ed25519.pub root@ADRESA_SERVERA:/tmp/kljuc.pub
```

Na serveru ga dopiši uz postojeće ključeve (tuđi ostaju). Fajl `/tmp/kljuc.pub` još ne briši:

```bash
mkdir -p ~/.ssh && chmod 700 ~/.ssh
(echo; tr -d '\r' < /tmp/kljuc.pub) >> ~/.ssh/authorized_keys
chmod 600 ~/.ssh/authorized_keys
ssh-keygen -lf ~/.ssh/authorized_keys
```

U novom prozoru proveri prijavu **samo ključem**:

```powershell
ssh -o PreferredAuthentications=publickey root@ADRESA_SERVERA
```

Treba da zatraži lozinku **ključa** (`Enter passphrase for key`), ili da te pusti bez pitanja ako
je ključ već otključan. Ako odbije prijavu, stani: dok ovo ne radi, ne menjaj lozinku ni
postavke prijave.

**Pitaj vlasnika da li mu treba SSH pristup.**

- **Treba mu:** neka ti pošalje svoj javni ključ (`.pub`), dopiši ga u isti fajl i neka proveri da
  se njime prijavljuje. Niže tada izaberi `prohibit-password`.
- **Dovoljna mu je konzola u pregledaču:** za nju treba root lozinka, pa mu javi novu ili je on
  sam resetuje iz Hetzner konzole.

Pošto je root lozinku poznavao još neko, promeni je (uz dogovor sa vlasnikom) i sačuvaj u
menadžeru lozinki. Posle isključivanja prijave lozinkom služi samo za konzolu u pregledaču.

```bash
passwd
```

### Svoj nalog i zatvaranje prijave lozinkom

Napravi svoj nalog:

```bash
adduser deploy
usermod -aG sudo deploy
install -d -m 700 -o deploy -g deploy /home/deploy/.ssh
```

Daj mu ključ. **Nov server** (root ima samo tvoj ključ):

```bash
install -m 600 -o deploy -g deploy /root/.ssh/authorized_keys /home/deploy/.ssh/authorized_keys
```

**Postojeći server** (samo tvoj ključ, bez tuđih):

```bash
tr -d '\r' < /tmp/kljuc.pub > /home/deploy/.ssh/authorized_keys
chown deploy:deploy /home/deploy/.ssh/authorized_keys
chmod 600 /home/deploy/.ssh/authorized_keys
rm /tmp/kljuc.pub
```

**Ne zatvaraj root prozor.** U drugom proveri da se novi nalog prijavljuje **ključem**:

```powershell
ssh -o PreferredAuthentications=publickey deploy@ADRESA_SERVERA
```

```bash
sudo whoami
```

Lozinka naloga sme da se traži tek za `sudo`. Ako prijava ne uspe ključem, stani i ne diraj
postavke prijave. Kad `sudo whoami` ispiše `root`, isključi prijavu lozinkom i prijavu kao root. U
fajl koji otvori prva komanda upiši tri reda:

```text
PasswordAuthentication no
KbdInteractiveAuthentication no
PermitRootLogin no
```

Ako vlasniku postojećeg servera treba SSH pristup, umesto poslednjeg reda upiši
`PermitRootLogin prohibit-password`.

```bash
sudo nano /etc/ssh/sshd_config.d/00-hardening.conf
sudo sshd -t
sudo systemctl restart ssh
sudo sshd -T | grep -iE '^(passwordauthentication|permitrootlogin|kbdinteractiveauthentication)'
```

Ispis mora da odgovara upisanom (`prohibit-password` se ispisuje kao `without-password`). Pre
zatvaranja starih prozora još jednom se prijavi iz novog.

Ažuriraj sistem i proveri automatske bezbednosne nadogradnje (u fajlu treba da stoje dve
vrednosti `"1"`; ako fajla nema, `sudo apt install unattended-upgrades`):

```bash
sudo apt update
sudo apt upgrade
cat /etc/apt/apt.conf.d/20auto-upgrades
```

Dodaj 4 GB swap prostora, da gradnja ne ostane bez memorije (mera opreza). Ako
`swapon --show` već ispisuje swap, preskoči ove komande osim restarta:

```bash
sudo fallocate -l 4G /swapfile
sudo chmod 600 /swapfile
sudo mkswap /swapfile
sudo swapon /swapfile
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
sudo reboot
```

## 6. Docker i kod

Po [zvaničnom uputstvu](https://docs.docker.com/engine/install/ubuntu/). Ako Docker već postoji i
`docker compose version` pokazuje 2.24 ili noviju, instalaciju preskoči i pokreni samo
`sudo apt install git` i `sudo usermod -aG docker deploy`. Ako postoji, ali je stariji ili nema
`docker compose`, uz dogovor sa vlasnikom prvo ukloni pakete navedene u zvaničnom uputstvu pod
„Uninstall old versions“, pa nastavi.

```bash
sudo apt update
sudo apt install ca-certificates curl git
sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
sudo chmod a+r /etc/apt/keyrings/docker.asc
sudo tee /etc/apt/sources.list.d/docker.sources <<EOF
Types: deb
URIs: https://download.docker.com/linux/ubuntu
Suites: $(. /etc/os-release && echo "${UBUNTU_CODENAME:-$VERSION_CODENAME}")
Components: stable
Architectures: $(dpkg --print-architecture)
Signed-By: /etc/apt/keyrings/docker.asc
EOF
sudo apt update
sudo apt install docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo usermod -aG docker deploy
```

Odjavi se i prijavi ponovo (članstvo u grupi `docker` daje prava ravna root-u). `docker compose
version` treba da pokaže 2.24 ili noviju. Zatim preuzmi kod, adresom sa GitHub strane
repozitorijuma:

```bash
git clone ADRESA_REPOZITORIJUMA strengthplanner
cd strengthplanner
```

Sve sledeće komande pokreću se iz tog foldera.

## 7. Domen

Dodaj **samo A zapis** (IPv4) ka adresi servera, **bez AAAA** (razlog je u
[Bezbednoj isporuci](deployment-security.md#tls)). Ako registar već ima AAAA zapis za to ime,
obriši ga.

- **Poddomen domena koji već stoji u Hetzner DNS-u** (na primer tuđ domen u istom projektu, uz
  saglasnost vlasnika): **DNS** → zona → dodaj A zapis sa imenom poddomena (na primer `trening`) i
  adresom servera. Postojeće zapise ne diraj. Ako zona ima CAA zapise, dodaj nov CAA zapis samo za
  poddomen (ime `trening`, vrednost `0 issue "letsencrypt.org"`). Aplikacija se tada otvara na `trening.domen.rs`; tu punu adresu upisuj
  svuda gde uputstvo kaže `tvoj-domen.rs`. Tuđ osnovni domen ne koristi: aplikacija pregledaču
  nalaže HTTPS i za sve poddomene adrese na kojoj radi.
- **Najjednostavnije za sopstveni domen:** zapis dodaj u panelu registra. Za to ne treba nikakva
  Hetzner uloga.
- **Ili Hetzner DNS** (traži ulogu Admin, ili da zonu napravi vlasnik): **DNS → Add zone** →
  upiši domen → prazna zona. U zoni dodaj A zapis sa imenom `@`. Zatim kod registra zameni
  name servere onima koje zona prikaže. Ako to ne uradiš za 28 dana, zona se briše. Za `.rs`
  domen izmena ide preko registra i može da traži potvrdu mejlom.

  Prazna Hetzner zona zamenjuje **sve** postojeće zapise domena. Ako se domen već koristi (pošta,
  drugi sajt), pre zamene name servera prepiši sve njegove zapise u novu zonu, a DNSSEC kod
  registra isključi, inače domen može da prestane da se razrešava.

Promena može da traje i do 48 sati. Provera: prva komanda pokazuje adresu servera, a druga ne
sme da pokaže nijednu IPv6 adresu.

```powershell
Resolve-DnsName tvoj-domen.rs -Type A
```

```powershell
Resolve-DnsName tvoj-domen.rs -Type AAAA
```

## 8. Storage Box za kopije

**Storage Boxes → Create Storage Box**:

- **Location:** u Nemačkoj ili Finskoj.
- **Type:** najmanji je dovoljan za ovu aplikaciju (procena).
- **Access:** dugačka nasumična lozinka, u menadžeru lozinki.
- **SSH support:** uključi (otvara port 23). **External reachability** je potrebna samo za pristup
  izvan Hetzner mreže; ako veza sa servera ne uspe, uključi i nju.

Ako koristiš **postojeći Storage Box u zajedničkom projektu**, za ovu aplikaciju napravi
**sub-account** sa sopstvenim folderom i SSH pristupom, i u koracima ispod koristi njegovo ime
(`uXXXXXX-subX`) i adresu (`uXXXXXX-subX.your-storagebox.de`). Ko upravlja projektom i dalje vidi
sve.

**Snapshots → Enable automatic snapshots:** samo dnevni, najviše **7**. Bez nedeljnih, mesečnih i
ručnih: politika privatnosti obećava da obrisani podaci nestaju iz kopija. Na zajedničkom boksu
ovo važi za ceo boks, a vraćanje snapshot-a vraća ceo boks unazad, pa se dogovorite.

Zatim na serveru uradi korake 2 i 3 iz
[Rezervnih kopija](deployment-security.md#podešavanje-sa-hetzner-storage-box-om) (ključ i
`config`).

**Pre nego što upišeš lozinku**, pri komandi `install-ssh-key` ssh prikaže otisak ključa i pita da
li da nastavi. Odgovori `yes` samo ako se otisak poklapa sa onim koji Hetzner
[objavljuje](https://docs.hetzner.com/storage/storage-box/general). Za ED25519 je na dan provere
bio `SHA256:XqONwb1S0zuj5A1CDxpOSuD2hnAArV1A3wKY7Z3sdgM`. Ako se ne slaže, stani. Isto uporedi i
ono što je zapisao `ssh-keyscan`:

```bash
ssh-keygen -lf secrets/backup-ssh/known_hosts
```

## 9. Pošta

Bez pošte aplikacija radi, ali nema potvrde adrese ni zaboravljene lozinke.

Servis mora da **ne prepisuje linkove**, jer bi kroz njega prošao token za novu lozinku.

| Servis | Praćenje klikova | Napomena |
|---|---|---|
| **Scaleway Transactional Email** (predlog) | ne prati i ne prepisuje linkove, [po njihovoj politici](https://www.scaleway.com/en/docs/transactional-email/reference-content/data-privacy/) | obrada u Francuskoj; traži karticu |
| Mailjet | može da se isključi u postavkama naloga; proveri na besplatnom planu | uslovi ga namenjuju profesionalnoj upotrebi |
| Brevo | isključuje se samo na zahtev, za Enterprise | nemoj ga koristiti za ovo |

Koraci za Scaleway:

1. Registracija na scaleway.com; tip organizacije **Personal project**; adresa i kartica (probna
   naplata od 1 EUR se vraća; virtuelne pripejd kartice ne prolaze).
2. Konzola → **Domains & Web Hosting → Transactional Email** → plan **Essential** → dodaj domen
   koji se nalazi van Scaleway-a. Poseban poddomen za slanje (na primer `posta.tvoj-domen.rs`)
   drži ove zapise odvojeno od ostale pošte.
3. U DNS dodaj zapise tačno onako kako ih konzola prikaže: **SPF**, **DKIM**, **DMARC** (počni sa
   `p=none`) i **MX**. Ako to ime već prima poštu, zadrži postojeći MX. Ako ne prima, MX je
   `blackhole.tem.scaleway.com.` (sve što tu stigne se gubi). SPF zapis sme da bude samo jedan po
   imenu.
4. U konzoli potvrdi da su zapisi dodati i klikni **Verify domain**, pa sačekaj potvrdu (do 48
   sati).
5. **IAM:** napravi aplikaciju, polisu sa dozvolom `TransactionalEmailEmailSmtpCreate` za taj
   projekat i API ključ. Izaberi da ključ ne ističe, ili zapiši datum: istekao ključ tiho
   zaustavlja poruke za lozinku. Tajni ključ se prikazuje jednom.

| `.env` | Vrednost |
|---|---|
| `MAIL_HOST` | `smtp.tem.scaleway.com` |
| `MAIL_PORT` | `587` |
| `MAIL_USER` | Project ID (na strani domena u konzoli) |
| `MAIL_PASSWORD` | tajni ključ |
| `MAIL_FROM` | `Strength Planner <no-reply@posta.tvoj-domen.rs>` |
| `MAIL_PROVIDER_NAME` | `Scaleway` |

Scaleway adrese primalaca, naslove i IP adresu slanja čuva dok je domen aktivan. Kada korisnik
traži brisanje svih podataka, brisanje tih zapisa tražiš od njihove podrške.

## 10. `.env` i prvo pokretanje

```bash
cp .env.example .env
chmod 600 .env
openssl rand -hex 24      # POSTGRES_PASSWORD
openssl rand -hex 24      # APP_DB_PASSWORD (druga vrednost)
openssl rand -base64 48   # JWT_KEY
openssl rand -base64 32   # RESTIC_PASSWORD
nano .env
```

Popuni ili izmeni:

```bash
POSTGRES_PASSWORD=...
APP_DB_PASSWORD=...
JWT_KEY=...
RESTIC_PASSWORD=...
COMPOSE_FILE=docker-compose.yml:docker-compose.tls.yml:docker-compose.backup.yml
APP_DOMAIN=tvoj-domen.rs
TLS_EMAIL=...
PRIVACY_CONTROLLER_NAME="..."
PRIVACY_CONTACT_EMAIL=...
# i redovi MAIL_ iz koraka 9
```

`PRIVACY_CONTROLLER_NAME` i `PRIVACY_CONTACT_EMAIL` su javni na strani `/privacy`.

**Ceo `.env` prepiši u menadžer lozinki.** Kopije baze ga ne sadrže, a bez `RESTIC_PASSWORD`
niko ne može da ih pročita.

Kada DNS pokazuje na server:

```bash
docker compose up -d --build
docker compose ps
docker compose logs api caddy backup
```

Prva gradnja preuzima slike i pakete i traje nekoliko minuta.

## 11. Provere

- `https://tvoj-domen.rs` se otvara, a `http://` preusmerava na njega:

  ```powershell
  curl.exe -I http://tvoj-domen.rs
  ```

  ```powershell
  curl.exe -I https://tvoj-domen.rs
  ```

  Drugi odgovor mora da nosi `Strict-Transport-Security`.
- Pročitaj ceo tekst na `/privacy`.
- Napravi nalog, otvori link iz poruke, zatraži novu lozinku. Pogledaj i neželjenu poštu. U
  izvornom tekstu poruke link mora da vodi pravo na tvoj domen.
- Prva kopija i proba vraćanja, na serveru:

  ```bash
  docker compose run --rm backup backup.sh
  docker compose run --rm backup verify.sh
  ```

  Treba da pišu „Kopija je sačuvana“ i „Proba vraćanja uspela“.
- Na telefonu instaliraj aplikaciju i postavi sliku profila snimljenu telefonom.

## 12. Posle puštanja

- Napravi proveru u nadzoru koji javlja kada javljanje izostane (na primer Healthchecks.io), sa
  periodom od jednog dana, i njenu adresu upiši u `BACKUP_PING_URL`, pa `docker compose up -d`.
- Nova verzija: [koraci](deployment-security.md#nova-verzija). Push na `main` sam po sebi ništa
  ne menja na serveru.
- Jednom mesečno ažuriraj server; automatske nadogradnje ne obuhvataju Docker i ne restartuju
  mašinu. Posle restarta kontejneri se podižu sami.

  ```bash
  sudo apt update && sudo apt upgrade
  test -f /var/run/reboot-required && sudo reboot
  ```

  Posle nove verzije aplikacije stare slike briše `docker image prune`.
- Obaveze oko podataka korisnika: [Politika privatnosti](deployment-security.md#politika-privatnosti).

## Izvori

- Hetzner: [uloge i članovi](https://docs.hetzner.com/cloud/general/faq/),
  [zaštitni zid](https://docs.hetzner.com/cloud/firewalls/getting-started/creating-a-firewall/),
  [server](https://docs.hetzner.com/cloud/servers/getting-started/creating-a-server),
  [Storage Box](https://docs.hetzner.com/storage/storage-box/getting-started/creating-a-storage-box/),
  [snapshot-ovi](https://docs.hetzner.com/storage/storage-box/snapshots),
  [DNS](https://docs.hetzner.com/networking/dns/getting-started/creating-a-zone),
  [obrada podataka](https://docs.hetzner.com/general/company-and-policy/data-protection-at-hetzner/)
- [Ubuntu: SSH](https://ubuntu.com/server/docs/how-to/security/openssh-server/),
  [automatske nadogradnje](https://documentation.ubuntu.com/security/security-updates/)
- Scaleway: [počinjanje](https://www.scaleway.com/en/docs/transactional-email/quickstart/),
  [SMTP](https://www.scaleway.com/en/docs/transactional-email/reference-content/smtp-configuration/),
  [dozvole](https://www.scaleway.com/en/docs/iam/reference-content/permission-sets/)
- [Brevo, o praćenju](https://community.brevo.com/t/no-way-to-disable-by-option-tracking-in-transactional-e-mail/201?page=2),
  [Mailjet, praćenje](https://documentation.mailjet.com/hc/en-us/articles/51109335532571-Email-Tracking-Pixels-and-Consent-CNIL-and-Garante-Guidance)
