# Od Hetzner servera do aplikacije na internetu

Korak po korak, redom. Zašto su postavke takve piše u [Bezbednoj isporuci](deployment-security.md).

Nazivi u Hetzner konzoli i kod drugih servisa provereni su 29. 11. 2026. na njihovim stranama.
Po ovom uputstvu je 1. 12. 2026 aplikacija puštena na postojeći server (korak 4A, Scaleway za poštu,
bez rezervnih kopija); provere iz koraka 14 i probno ponovno pokretanje servera prošli su. Koraci 4B,
10 i 9b (Resend) nisu izvršeni na pravom serveru. Ako se ekran ne poklapa sa tekstom, stani i
proveri pre nego što nastaviš.

## Kako se čita

Svaki korak počinje oznakom **gde** se radi:

| Oznaka | Šta znači |
|---|---|
| **PREGLEDAČ** | Hetzner konzola ili sajt nekog servisa |
| **RAČUNAR** | PowerShell na tvom računaru (blokovi `powershell`) |
| **SERVER** | prozor u kom si prijavljen na server preko SSH (blokovi `bash`) |

**Kako se dolazi na SERVER:** na računaru otvoriš PowerShell, upišeš `ssh root@ADRESA_SERVERA` i
prijaviš se. Od tog trenutka sve što kucaš u tom prozoru izvršava se na serveru, dok ne upišeš
`exit`. Red se tada završava znakom `#` ili `$`, a počinje imenom korisnika i servera (na primer
`root@server:~#`). Ako vidiš `PS C:\...>`, i dalje si na svom računaru.

- Tekst se u taj prozor lepi **desnim klikom** (ili `Ctrl+V`).
- Dok kucaš lozinku **ništa se ne prikazuje**, ni zvezdice. To je u redu: ukucaj je i pritisni
  Enter.
- `Ctrl+C` prekida naredbu koja se vrti.
- Naredbe iz jednog bloka možeš da nalepiš odjednom. Pročitaj ispis pre sledećeg koraka.

U naredbama zameni:

| Piše | Upiši |
|---|---|
| `ADRESA_SERVERA` | IPv4 adresu servera |
| `tvoj-domen.rs` | domen ili poddomen na kom će aplikacija raditi |
| `uXXXXXX` | korisničko ime svog Storage Box-a |

Lozinke i ključeve ne šalji nikome porukom i ne upisuj ih u fajlove koji idu u git.

## Redosled

- [ ] 0. Priprema
- [ ] 1. Provere u Hetzner konzoli
- [ ] 2. Prva prijava na server
- [ ] 3. Pregled servera (ništa se ne menja)
- [ ] 4. Prijava na server: lozinka ili ključ
- [ ] 5. Ažuriranje i swap
- [ ] 6. Docker
- [ ] 7. Kod aplikacije
- [ ] 8. Domen
- [ ] 9. Pošta (može i kasnije)
- [ ] 10. Rezervne kopije (preporučeno)
- [ ] 11. Fajl `.env`
- [ ] 12. Gradnja i oslobađanje portova 80 i 443
- [ ] 13. Prvo pokretanje
- [ ] 14. Provere
- [ ] 15. Posle puštanja i nove verzije

## 0. Priprema

- Server na Hetzner-u. Ako ga tek praviš, prvo prođi [Dodatak A](#dodatak-a-nov-server). Ako je u
  tuđem projektu, pročitaj [Dodatak B](#dodatak-b-tuđ-projekat-i-tuđ-server).
- IPv4 adresa servera i root pristup (lozinka ili SSH ključ).
- Domen ili poddomen.
- Menadžer lozinki.
- Za poštu: nalog kod servisa za poštu (korak 9; za neke treba platna kartica). Za kopije: Storage
  Box (plaća se mesečno).

## 1. Provere u Hetzner konzoli

**PREGLEDAČ** — <https://console.hetzner.com> → projekat.

1. **Servers** → klikni na server. Proveri:
   - **Location** je Falkenstein, Nuremberg ili Helsinki (Evropska unija; politika privatnosti to
     obećava),
   - **x86**, sa bar **4 GB** memorije (ARM nije isproban; 4 GB je procena, gradnja na serveru nije
     merena),
   - gore desno je prekidač **ON** (server radi),
   - zapiši IPv4 adresu.
2. Na istoj strani, pod **Options**, dugme za **Backups** treba da kaže **Enable**, što znači da su
   isključene. Ne uključuj ih i ne pravi snapshot-ove: to su nešifrovane slike diska sa bazom i
   lozinkama. Ako su već uključene, **nemoj ih sam gasiti**: gašenje odmah i trajno briše postojeće
   kopije. O tome odlučuje vlasnik servera.
3. **Firewalls** → klikni na zid primenjen na server.

   **Na serveru koji već radi, sada samo prepiši pravila** i proveri da propuštaju TCP 22, 80 i 443.
   Druga pravila ne briši i nov zid ne primenjuj dok sa vlasnikom ne utvrdiš koji su portovi u
   upotrebi (to se vidi u koraku 3). Pravila ispod važe za server na kom radi samo ova aplikacija.
   - Pod **Resources** treba da stoji samo ovaj server. Ako zid štiti još nešto, ne menjaj ga: skini
     server sa njega i napravi nov zid.
   - Na strani servera, pod **Firewalls**, ne sme da bude još neki zid (pravila se sabiraju).
   - Prepiši zatečena pravila, da bi mogao da ih vratiš.
   - **Inbound** treba da ima tačno ova tri pravila, sva sa bilo koje IPv4 i IPv6 adrese:

     | Protokol | Port | Za šta |
     |---|---|---|
     | TCP | 22 | SSH |
     | TCP | 80 | sertifikat i preusmeravanje na HTTPS |
     | TCP | 443 | aplikacija |

   - **Outbound** ostavi prazan: dok nema pravila, sav izlazni saobraćaj je dozvoljen. Ako pravila
     postoje, moraju da propuštaju TCP 80, 443, 587 i 23, DNS (TCP i UDP 53) i tačno vreme
     (UDP 123), pa ih je najjednostavnije ukloniti.
   - Ako server nema zid: **Firewalls → Create Firewall**, dodaj ova pravila i primeni ga na server.

## 2. Prva prijava na server

**RAČUNAR** — otvori PowerShell (Start → upiši `powershell`).

```powershell
ssh root@ADRESA_SERVERA
```

- Pri prvoj prijavi pita `Are you sure you want to continue connecting?` i prikaže otisak servera.
  Ako hoćeš da ga proveriš: u konzoli na strani servera klikni dugme `>_`, prijavi se kao root i
  pokreni `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub`. Otisci treba da budu isti. Zatim
  upiši `yes`.
- Upiši root lozinku (ne vidi se) i pritisni Enter.

**Uspeh:** red sada počinje sa `root@...` i završava se sa `#`. Od sada si na serveru.

**Ako ne ide:** `Permission denied` znači pogrešnu lozinku; `Connection timed out` znači pogrešnu
adresu, ugašen server ili zid bez pravila za port 22.

## 3. Pregled servera

**SERVER** — ove naredbe **ništa ne menjaju**. Pokreni ih i pročitaj ispis.

```bash
head -3 /etc/os-release; nproc; free -h; df -h /; swapon --show
ss -tlnp
command -v docker && docker ps -a && docker volume ls
ls /home; id deploy
ssh-keygen -lf /root/.ssh/authorized_keys
sshd -T | grep -iE '^(passwordauthentication|permitrootlogin|kbdinteractiveauthentication|pubkeyauthentication|authorizedkeysfile)'
ufw status
crontab -l
systemctl list-timers --all --no-pager
systemctl list-units --type=service --state=running --no-pager
```

Poruka da neka naredba ili fajl ne postoji (`not found`, `No such file`, `no crontab`) nije greška.

| Šta gledaš | Šta treba | Ako nije tako |
|---|---|---|
| prve tri linije | Ubuntu 22.04 ili noviji | stani i pitaj za pomoć |
| `df -h /` | bar 15 GB slobodno (procena) | oslobodi prostor uz dogovor sa vlasnikom |
| `ss -tlnp` | koji programi slušaju na `:80` i `:443` | zapiši ih: korak 12 |
| `ss -tlnp` | niko ne sluša na `:5000` | zapamti: u koraku 11 postavi `API_PORT` |
| `id deploy` | `no such user` | nalog već postoji: ne pravi ga i ne diraj, pitaj vlasnika |
| `docker ps -a` | prazno, ili Docker ne postoji | postojeće kontejnere zapiši; ne briši ih |
| `ssh-keygen -lf` | spisak ključeva koji imaju root pristup | nepoznat ključ prijavi vlasniku |
| `ufw status` | `inactive` ili ga nema | ako je `active`, dozvoli portove: `ufw allow 80/tcp` i `ufw allow 443/tcp` |

Ako nisi siguran šta neki red znači, sačuvaj ceo ispis i pitaj pre koraka 4. U njemu nema lozinki.

## 4. Prijava na server: lozinka ili ključ

Botovi na internetu neprestano pokušavaju da pogode root lozinku. Izaberi jedan put.

### 4A. Zadržati prijavu lozinkom

Ovde se ništa u prijavi ne menja. Dva uslova:

- lozinka je **nasumična i dugačka, bar 20 znakova**, i stoji u menadžeru lozinki. Ako nije,
  promeni je naredbom `passwd` (uz dogovor sa vlasnikom).
- preporučeno: uključi `fail2ban`, koji privremeno blokira adrese sa kojih stižu promašene lozinke.

**SERVER**

```bash
apt update
apt install fail2ban
systemctl enable --now fail2ban
fail2ban-client status sshd
```

**Uspeh:** ispis počinje sa `Status for the jail: sshd`. Ako i ti pogrešiš lozinku više puta
zaredom, tvoja adresa biva blokirana na deset minuta; tada sačekaj, ili iz konzole u pregledaču
pokreni `fail2ban-client unban --all`.

U daljim koracima radiš kao `root`. Preskoči 4B i idi na korak 5.

### 4B. Preći na prijavu ključem (sigurnije)

**RAČUNAR** — napravi ključ. Ako `id_ed25519` već postoji, nemoj ga prepisati.

```powershell
ssh-keygen -t ed25519
```

Prihvati ponuđenu putanju i zadaj lozinku ključa. Zatim, u drugom PowerShell prozoru, pošalji
**javni** deo na server:

```powershell
scp $env:USERPROFILE\.ssh\id_ed25519.pub root@ADRESA_SERVERA:/tmp/kljuc.pub
```

**SERVER** — dopiši ga uz postojeće ključeve (tuđi ostaju). Fajl `/tmp/kljuc.pub` još ne briši:

```bash
mkdir -p ~/.ssh && chmod 700 ~/.ssh
(echo; tr -d '\r' < /tmp/kljuc.pub) >> ~/.ssh/authorized_keys
chmod 600 ~/.ssh/authorized_keys
ssh-keygen -lf ~/.ssh/authorized_keys
```

**RAČUNAR** — u novom prozoru proveri prijavu samo ključem:

```powershell
ssh -o PreferredAuthentications=publickey root@ADRESA_SERVERA
```

Treba da zatraži lozinku **ključa** (`Enter passphrase for key`). **Ako odbije prijavu, stani**: ne
menjaj lozinku ni postavke.

Ako server ima vlasnika koji se prijavljuje preko SSH, prvo se dogovorite: ili ti pošalje svoj
`.pub` ključ koji dopišeš u isti fajl (pa proverite da radi), ili mu javiš novu root lozinku za
konzolu u pregledaču. Zatim po dogovoru promeni root lozinku naredbom `passwd`.

**SERVER** — napravi svoj nalog (`adduser` traži lozinku; zapamti je, traži je `sudo`):

```bash
adduser deploy
usermod -aG sudo deploy
install -d -m 700 -o deploy -g deploy /home/deploy/.ssh
tr -d '\r' < /tmp/kljuc.pub > /home/deploy/.ssh/authorized_keys
chown deploy:deploy /home/deploy/.ssh/authorized_keys
chmod 600 /home/deploy/.ssh/authorized_keys
rm /tmp/kljuc.pub
```

**Ne zatvaraj root prozor.** **RAČUNAR**, novi prozor:

```powershell
ssh -o PreferredAuthentications=publickey deploy@ADRESA_SERVERA
```

Tu pokreni `sudo whoami`. Kad ispiše `root`, **SERVER**:

```bash
sudo nano /etc/ssh/sshd_config.d/00-hardening.conf
```

Upiši tri reda (za vlasnika kom treba SSH ključem umesto trećeg: `PermitRootLogin
prohibit-password`), pa sačuvaj sa `Ctrl+O`, Enter, i izađi sa `Ctrl+X`:

```text
PasswordAuthentication no
KbdInteractiveAuthentication no
PermitRootLogin no
```

```bash
sudo sshd -t
sudo systemctl restart ssh
sudo sshd -T | grep -iE '^(passwordauthentication|permitrootlogin|kbdinteractiveauthentication)'
```

**Uspeh:** `sshd -t` ne ispisuje ništa, a poslednja naredba ispisuje upisane vrednosti
(`prohibit-password` se prikazuje kao `without-password`). Pre zatvaranja starih prozora prijavi se
još jednom iz novog. U daljim koracima radiš kao `deploy`.

## 5. Ažuriranje i swap

**SERVER**

```bash
sudo apt update
sudo apt upgrade
```

Na pitanje `Do you want to continue?` odgovori `Y`. Ako se pojavi prozor o izmenjenom
konfiguracionom fajlu, izaberi **keep the local version currently installed**. Ako pita koje
servise da restartuje, potvrdi ponuđeno sa Enter.

Automatske bezbednosne nadogradnje:

```bash
cat /etc/apt/apt.conf.d/20auto-upgrades
```

Treba da ima dva reda sa `"1"`. Ako fajla nema: `sudo apt install unattended-upgrades`.

Swap (pomoćna memorija na disku, da gradnja ne ostane bez memorije). Prvo proveri:

```bash
swapon --show
```

Ako ispisuje nešto, swap već postoji i sledeći blok preskoči. Ako ne ispisuje ništa:

```bash
sudo fallocate -l 4G /swapfile
sudo chmod 600 /swapfile
sudo mkswap /swapfile
sudo swapon /swapfile
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
```

Restart (veza se prekida, to je očekivano):

```bash
sudo reboot
```

Sačekaj minut, pa se prijavi ponovo kao u koraku 2 (kao `root`, ili kao `deploy` posle 4B).

## 6. Docker

**SERVER** — prvo proveri da li već postoji:

```bash
docker compose version
docker buildx version
ls /etc/apt/sources.list.d/
```

- Compose je **2.24 ili noviji**, a `buildx` **0.17 ili noviji**: preskoči instalaciju, pokreni samo
  `sudo apt install git`.
- Docker postoji, ali je verzija starija ili `docker compose` ne postoji: uz dogovor sa vlasnikom
  prvo ukloni pakete navedene pod „Uninstall old versions“ u
  [zvaničnom uputstvu](https://docs.docker.com/engine/install/ubuntu/), pa instaliraj.
- Ne postoji: instaliraj.
- Ako u ispisu poslednje naredbe već stoji `docker.list` (starije dodat Docker repozitorijum), uz
  dogovor sa vlasnikom ga prvo skloni, inače `apt update` prijavljuje sukob:
  `sudo mv /etc/apt/sources.list.d/docker.list ~/docker.list.stari`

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
```

**Samo ako radiš kao `deploy`** (4B), dozvoli mu Docker i prijavi se ponovo (`exit`, pa `ssh`).
Članstvo u grupi `docker` daje prava ravna root-u.

```bash
sudo usermod -aG docker deploy
```

Provera:

```bash
docker compose version
sudo docker run --rm hello-world
```

**Uspeh:** verzija 2.24 ili novija i poruka `Hello from Docker!`.

## 7. Kod aplikacije

Repozitorijum je na GitHub-u. Ako je privatan, serveru treba **ključ samo za čitanje** (deploy
key); GitHub lozinka naloga ne radi. Isto radi i za javan repozitorijum.

**SERVER** — napravi ključ i ispiši javni deo:

```bash
ssh-keygen -t ed25519 -N '' -f ~/.ssh/github_sp
cat ~/.ssh/github_sp.pub
```

**PREGLEDAČ** — na GitHub strani repozitorijuma: **Settings → Deploy keys → Add deploy key**. Naslov
po želji, nalepi ispisani red, **Allow write access ne štikliraj**, pa **Add key**. Ko ima root na
serveru može da pročita ovaj ključ, a njime može samo da čita ovaj repozitorijum.

**SERVER**

```bash
cd ~
GIT_SSH_COMMAND='ssh -i ~/.ssh/github_sp -o IdentitiesOnly=yes' git clone git@github.com:MatejaJankovic/strength-planner.git strengthplanner
```

Pri prvom povezivanju ssh prikaže otisak GitHub-a. Odgovori `yes` samo ako je
`SHA256:+DiY3wvvV6TuJJhbpZisF/zLDA0zPMSvHdkr4UvCOqU` (ED25519, GitHub ga
[objavljuje](https://docs.github.com/en/authentication/keeping-your-account-and-data-secure/githubs-ssh-key-fingerprints)).

```bash
cd ~/strengthplanner
git config core.sshCommand 'ssh -i ~/.ssh/github_sp -o IdentitiesOnly=yes'
git pull
ls -a
```

**Uspeh:** `git pull` kaže `Already up to date.`, a među fajlovima su `docker-compose.yml`,
`.env.example` i folder `deploy`.

**Sve sledeće naredbe na serveru pokreću se iz ovog foldera.** Posle nove prijave prvo upiši
`cd ~/strengthplanner`.

## 8. Domen

Domen mora da pokazuje na server **samo A zapisom** (IPv4), bez AAAA (razlog je u
[Bezbednoj isporuci](deployment-security.md#tls)). Aplikacija pregledaču nalaže HTTPS i za sve
poddomene adrese na kojoj radi, pa tuđ osnovni domen koristi samo uz dogovor sa vlasnikom; inače
koristi poddomen.

**PREGLEDAČ** — tamo gde se vodi DNS domena:

- **Domen već pokazuje na ovaj server:** proveri da postoji A zapis sa adresom servera. Ako postoji
  AAAA zapis za isto ime, obriši ga (uz dogovor sa vlasnikom).
- **Poddomen domena koji je u Hetzner DNS-u** (potrebna uloga Admin): **DNS** → zona → dodaj A
  zapis sa imenom poddomena (na primer `trening`) i adresom servera. Postojeće zapise ne diraj. Ako
  zona ima CAA zapise, dodaj CAA zapis i za poddomen (ime `trening`, vrednost
  `0 issue "letsencrypt.org"`). Aplikacija se tada otvara na `trening.domen.rs`, i to je tvoj
  `tvoj-domen.rs`.
- **Sopstveni domen:** A zapis dodaj u panelu registra. Ako ga prebacuješ na Hetzner DNS, prazna
  zona zamenjuje **sve** postojeće zapise: prvo ih prepiši u novu zonu i kod registra isključi
  DNSSEC.

**RAČUNAR** — provera (promena ume da traje i do 48 sati):

```powershell
Resolve-DnsName tvoj-domen.rs -Type A
```

```powershell
Resolve-DnsName tvoj-domen.rs -Type AAAA
```

**Uspeh:** prva naredba ispisuje adresu servera; druga ne ispisuje nijednu IPv6 adresu.

## 9. Pošta

Bez pošte aplikacija radi, ali nema potvrde adrese, zaboravljene lozinke ni promene adrese. **Ako je preskačeš**,
redove `MAIL_` u koraku 11 ostavi prazne i idi na korak 10; kako se dodaje kasnije piše u
koraku 15.

Servis mora da **ne prepisuje linkove**, jer bi kroz njega prošao token za novu lozinku.

| Servis | Praćenje klikova | Gde čuva podatke | Napomena |
|---|---|---|---|
| **Scaleway Transactional Email** (predlog) | [ne prati i ne prepisuje linkove](https://www.scaleway.com/en/docs/transactional-email/reference-content/data-privacy/) | u Francuskoj | 300 poruka mesečno besplatno, preko toga 0,25 € na 1000; traži karticu |
| Resend | [isključeno dok ga sam ne uključiš](https://resend.com/docs/dashboard/domains/tracking) | [u SAD](https://resend.com/security/gdpr), bez obzira na izabrani region slanja | bez kartice i bez odobravanja; besplatno 100 poruka dnevno i 3000 mesečno; poruke i zapise čuva 30 dana |
| Mailjet | može da se isključi u postavkama naloga; proveri na besplatnom planu | proveri | uslovi ga namenjuju profesionalnoj upotrebi |
| Brevo | [na besplatnom planu se ne isključuje](https://community.brevo.com/t/no-way-to-disable-by-option-tracking-in-transactional-e-mail/201?page=2), samo se anonimizuje | u Evropskoj uniji | nemoj ga koristiti za ovo; [uslovi](https://www.brevo.com/legal/termsofuse/) (tačka 1.3) isključuju neprofesionalnu upotrebu, a besplatne poruke nose Brevo oznaku |

Stanje na stranicama servisa 1. decembra 2026; uslovi i cene se menjaju, pa ih proveri pre otvaranja
naloga.

**Izbor:** **Scaleway** drži podatke u Evropskoj uniji, pa politika privatnosti ne traži ništa novo.
**Resend** je jednostavniji za otvaranje, ali podatke čuva u SAD. Politika privatnosti to tada kaže
(`MAIL_DATA_LOCATION=US`), ali ne navodi po kom osnovu se prenose. Resend
[ne potpisuje ugovore po propisima pojedinih zemalja](https://resend.com/security/gdpr), pa ni
srpske standardne ugovorne klauzule, a klauzule iz njegovog
[ugovora o obradi](https://resend.com/legal/dpa) odnose se na prenose iz Evropskog ekonomskog
prostora, Ujedinjenog Kraljevstva i Švajcarske. Pre puštanja sa Resend-om onaj ko odgovara za
podatke mora da utvrdi osnov prenosa (Zakon o zaštiti podataka o ličnosti, čl. 64–69) i da ga
dopiše u politiku privatnosti.

U oba slučaja poruke idu sa posebnog poddomena, na primer `posta.tvoj-domen.rs`, da reputacija
slanja ne zavisi od ostatka domena.

### 9a. Scaleway

**Cena.** Plan **Essential** nema pretplatu: 300 poruka mesečno je besplatno, a svaka preko toga
naplaćuje se automatski (0,25 € na 1000). Tvrde gornje granice troška nema, samo obaveštenja.
Aplikacija zato dobija `MAIL_DAILY_LIMIT=9`, što je najviše 279 poruka u mesecu od 31 dana. Brojač
se vraća na nulu kada se API ponovo pokrene, a probne poruke se ne broje, pa uključi i obaveštenje o
potrošnji (korak 3 ispod). Ako ti 9 dnevno bude malo, i sa 90 dnevno trošak ostaje ispod 1 € mesečno.
**Plan Scale ne biraj:** ima mesečnu pretplatu i obavezu od 30 dana.

**PREGLEDAČ** — nalog:

1. Registruj se na scaleway.com. Kod podataka o organizaciji izaberi **Personal project**. Telefon
   nije obavezan.
2. Dodaj karticu: **Add credit card**. Probna rezervacija od 1 € vraća se za nekoliko dana.
   Virtuelne i pripejd kartice ne prolaze.
3. Meni gore desno → **Billing** → **Consumption** → **Billing alerts** → **+ Create a billing
   alert**: mesečni budžet 1 €, obaveštenje na email.

**PREGLEDAČ** — domen:

4. U bočnom meniju, pod **Domains & Web Hosting**, otvori **Transactional Email** → izaberi plan
   **Essential** → **Add a domain external to Scaleway** → upiši `posta.tvoj-domen.rs` →
   **Validate domain name**.
5. Konzola prikazuje četiri zapisa (na stranici domena i na kartici **DNS records**). Sva četiri
   dodaj u DNS po uputstvu ispod. Vrednosti uvek prepiši iz konzole.
6. Kada ih dodaš, štikliraj da su dodati i klikni **Verify domain**. Potvrda ume da traje i do 48
   sati.

**PREGLEDAČ** — zapisi u Hetzner DNS-u (ako se DNS domena vodi drugde, dodaju se tamo):

console.hetzner.com → projekat u kom je zona → u levom meniju **DNS** → klikni na zonu
`tvoj-domen.rs`. U **Record overview** stoje postojeći zapisi: **ne menjaj ih**. Nov zapis se dodaje
tako što u polju **Type** izabereš vrstu, popuniš ostala polja i klikneš **Add**.

Polje **Name** upisuje se **bez domena**: Hetzner ga sam dopisuje. Ako Scaleway prikaže
`nesto._domainkey.posta.tvoj-domen.rs`, u polje ide `nesto._domainkey.posta`.

| Zapis | Type | Name | Value |
|---|---|---|---|
| SPF | TXT | `posta` | iz konzole, na primer `"v=spf1 include:_spf.tem.scaleway.com -all"` |
| DKIM | TXT | iz konzole, bez domena (završava se sa `._domainkey.posta`) | iz konzole, pod navodnicima |
| DMARC | TXT | `_dmarc.posta` | `"v=DMARC1; p=none"` |
| MX | MX | `posta` | `blackhole.tem.scaleway.com.` sa tačkom na kraju, prioritet `10` |

- TXT vrednost stoji pod navodnicima. Dugačak DKIM ključ deli se na delove od najviše 255 znakova,
  svaki pod navodnicima, u **istom** zapisu: `"prvi deo" "drugi deo"`. Posle čuvanja proveri da
  ništa nije odsečeno.
- Ako forma za MX nema posebno polje za prioritet, u **Value** upiši
  `10 blackhole.tem.scaleway.com.`
- MX na `blackhole` znači da se pošta poslata na `posta.tvoj-domen.rs` gubi, što je za adresu
  `no-reply` u redu. Ne dodaji ga na ime koje već prima poštu.

**RAČUNAR** — provera:

```powershell
Resolve-DnsName posta.tvoj-domen.rs -Type TXT
```

```powershell
Resolve-DnsName posta.tvoj-domen.rs -Type MX
```

```powershell
Resolve-DnsName _dmarc.posta.tvoj-domen.rs -Type TXT
```

**PREGLEDAČ** — ključ za slanje:

7. Meni gore desno → **IAM & API keys** → **Applications** → **Create application** (ime, na primer
   `strengthplanner-posta`).
8. **IAM** → **Policies** → **Create policy**: nosilac je ta aplikacija, dozvola
   `TransactionalEmailEmailSmtpCreate`, obim samo taj projekat → **Create policy**.
9. **IAM & API keys** → **API keys** → **Generate API key**, nosilac ta aplikacija. Rok: **Never**,
   ili zapiši datum, jer istekao ključ zaustavlja poruke. Za Object Storage izaberi **No**.
   **Secret key** se prikazuje samo jednom: odmah ga sačuvaj u menadžer lozinki. Ne šalji ga nikome.

| `.env` | Vrednost |
|---|---|
| `MAIL_HOST` | `smtp.tem.scaleway.com` |
| `MAIL_PORT` | `587` |
| `MAIL_USER` | Project ID projekta u kom je domen (na strani domena u konzoli) |
| `MAIL_PASSWORD` | secret key (korak 9) |
| `MAIL_FROM` | `"Strength Planner <no-reply@posta.tvoj-domen.rs>"` |
| `MAIL_PROVIDER_NAME` | `Scaleway` |
| `MAIL_DATA_LOCATION` | `EU` |
| `MAIL_DAILY_LIMIT` | `9` |

Scaleway sadržaj poruke briše pošto je obradi, a adrese primalaca i zapise o slanju čuva dok je domen
aktivan. Kada korisnik traži brisanje svih podataka, brisanje tih zapisa tražiš od njihove podrške.

### 9b. Resend

**PREGLEDAČ**

1. Registruj se na resend.com (moraš da imaš 18 godina).
2. **Domains → Add Domain** → `posta.tvoj-domen.rs`, region **eu-west-1** (određuje samo odakle se
   šalje; podaci su i tada u SAD).
3. U DNS dodaj zapise tačno onako kako ih Resend prikaže: **MX** i **TXT** (SPF) na `send.posta`, i
   **TXT** (DKIM) na `resend._domainkey.posta`. U Hetzner DNS-u ime se piše bez domena, a vrednost
   MX zapisa sa tačkom na kraju
   ([Resend za Hetzner](https://www.resend.com/docs/knowledge-base/hetzner)).
4. Dodaj i **DMARC**, ako ga domen još nema: **TXT** na `_dmarc`, vrednost `v=DMARC1; p=none;`.
5. Klikni **Verify** i sačekaj da status bude *Verified* (obično nekoliko minuta, najviše 72 sata).
6. U postavkama domena proveri da su **Click Tracking** i **Open Tracking** isključeni. **Nemoj
   dodavati poddomen za praćenje** (tracking subdomain): jednom dodat više ne može da se ukloni.
7. **API Keys → Create API Key**: dozvola **Sending access**, ograničena na taj domen. Ključ se
   prikazuje jednom: odmah ga sačuvaj u menadžer lozinki.

| `.env` | Vrednost |
|---|---|
| `MAIL_HOST` | `smtp.resend.com` |
| `MAIL_PORT` | `587` |
| `MAIL_USER` | `resend` (baš ta reč) |
| `MAIL_PASSWORD` | API ključ |
| `MAIL_FROM` | `"Strength Planner <no-reply@posta.tvoj-domen.rs>"` |
| `MAIL_PROVIDER_NAME` | `Resend` |
| `MAIL_DATA_LOCATION` | `US` |
| `MAIL_DAILY_LIMIT` | `90` (ispod Resend-ovih 100 dnevno) |

Resend traži da se manje od 4 % poruka odbije kao nedostavljivo, i može da zaustavi nalog. Uz mali
broj poruka i jedna pogrešno otkucana adresa to pređe, pa posle prvih registracija pogledaj
**Emails** u Resend-u. Kada korisnik traži brisanje svih podataka, zapisi se brišu sami posle 30
dana; ranije brisanje tražiš od njihove podrške.

## 10. Rezervne kopije

Aplikacija svake noći šalje šifrovanu kopiju baze na **Storage Box**, prostor odvojen od servera.
Bez toga kvar ili brisanje servera znači gubitak svih naloga i treninga.

**Ako ih preskačeš:** u koraku 11 u redu `COMPOSE_FILE` izostavi `docker-compose.backup.yml`. Ništa
drugo ne menjaš: politika privatnosti i ekran za brisanje naloga tada sami kažu da kopija nema.
Podaci koji se izgube sa serverom ne mogu da se vrate, pa to reci korisnicima. Ne pravi ni ručne
kopije baze koje čuvaš, jer politika kaže da ih nema.

Pre puštanja bez kopija proveri u konzoli da na serveru **Backups** nisu uključene (dugme treba da
kaže **Enable**) i da pod **Snapshots** nema snimaka tog servera. Ako ih ima, to su kopije cele baze,
pa se dogovori sa vlasnikom da se uklone pre nego što aplikaciju koristi iko osim tebe.

Cena najmanjeg paketa (BX11, 1 TB) na dan provere bila je 3,20 € mesečno bez PDV-a, bez minimalnog
ugovora ([stranica](https://www.hetzner.com/storage/storage-box/)); jednokratnu naknadu proveri pri
poručivanju. Plaća vlasnik projekta.

**PREGLEDAČ** — **Storage Boxes → Create Storage Box**:

- **Location:** Nemačka ili Finska.
- **Type:** BX11.
- **Access:** dugačka nasumična lozinka, u menadžeru lozinki.
- **SSH support:** uključi (otvara port 23). **External reachability** uključi samo ako veza sa
  servera ne uspe.
- Posle pravljenja zapiši korisničko ime (`uXXXXXX`) i adresu (`uXXXXXX.your-storagebox.de`).
- **Snapshots → Enable automatic snapshots:** samo dnevni, najviše **7**. Bez nedeljnih, mesečnih i
  ručnih: politika privatnosti obećava da obrisani podaci nestaju iz kopija.

Na **postojećem** Storage Box-u u zajedničkom projektu napravi **sub-account** sa svojim folderom i
SSH pristupom i koristi njegovo ime (`uXXXXXX-subX`) i adresu. Snapshot-ovi tada važe za ceo boks,
pa se dogovorite.

**SERVER** — napravi ključ kojim server pristupa boksu:

```bash
cd ~/strengthplanner
mkdir -p secrets/backup-ssh && chmod 700 secrets secrets/backup-ssh
ssh-keygen -t ed25519 -N '' -f secrets/backup-ssh/id_ed25519
cat secrets/backup-ssh/id_ed25519.pub | ssh -p23 uXXXXXX@uXXXXXX.your-storagebox.de install-ssh-key
```

**Pre nego što upišeš lozinku boksa**, ssh prikaže otisak ključa i pita da li da nastavi. Odgovori
`yes` samo ako se poklapa sa onim koji Hetzner
[objavljuje](https://docs.hetzner.com/storage/storage-box/general); za ED25519 je na dan provere
bio `SHA256:XqONwb1S0zuj5A1CDxpOSuD2hnAArV1A3wKY7Z3sdgM`.

```bash
ssh-keyscan -p 23 -t ed25519 uXXXXXX.your-storagebox.de > secrets/backup-ssh/known_hosts
ssh-keygen -lf secrets/backup-ssh/known_hosts
```

Drugi red mora da pokaže isti otisak. Zatim napravi fajl sa postavkama veze:

```bash
nano secrets/backup-ssh/config
```

Nalepi ovo, zameni `uXXXXXX` na oba mesta, sačuvaj (`Ctrl+O`, Enter, `Ctrl+X`):

```text
Host storagebox
  HostName uXXXXXX.your-storagebox.de
  Port 23
  User uXXXXXX
  IdentityFile ~/.ssh/id_ed25519
  ConnectTimeout 30
  ServerAliveInterval 60
  ServerAliveCountMax 3
```

## 11. Fajl `.env`

U njemu su sve lozinke i postavke servera. Ne ide u git i ne šalje se nikome.

**SERVER** — ceo ovaj blok pravi fajl i upisuje nasumične lozinke, ništa ne prepisuješ. Ako
`.env` već postoji, blok ga ne dira: baza pamti lozinku iz prvog pokretanja, a bez prvobitne
`RESTIC_PASSWORD` stare kopije ne mogu da se pročitaju.

```bash
cd ~/strengthplanner
if [ -e .env ]; then
  echo ".env vec postoji, nista nije menjano"
else
  cp .env.example .env
  chmod 600 .env
  sed -i "s|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=$(openssl rand -hex 24)|" .env
  sed -i "s|^APP_DB_PASSWORD=.*|APP_DB_PASSWORD=$(openssl rand -hex 24)|" .env
  sed -i "s|^JWT_KEY=.*|JWT_KEY=$(openssl rand -base64 48)|" .env
  sed -i "s|^RESTIC_PASSWORD=.*|RESTIC_PASSWORD=$(openssl rand -base64 32)|" .env
  echo ".env je napravljen"
fi
```

Dodaj red koji kaže koji se fajlovi koriste. **Sa rezervnim kopijama:**

```bash
grep -q '^COMPOSE_FILE=' .env || echo 'COMPOSE_FILE=docker-compose.yml:docker-compose.tls.yml:docker-compose.backup.yml' >> .env
```

**Bez rezervnih kopija** (umesto prethodnog):

```bash
grep -q '^COMPOSE_FILE=' .env || echo 'COMPOSE_FILE=docker-compose.yml:docker-compose.tls.yml' >> .env
```

Ako je u koraku 3 neko već slušao na portu 5000, prebaci API na slobodan port:

```bash
sed -i 's|^API_PORT=.*|API_PORT=5001|' .env
```

Zatim otvori fajl i popuni ostalo:

```bash
nano .env
```

Kroz fajl se krećeš strelicama; vrednost se piše odmah iza `=`, bez razmaka.

| Red | Šta upisati |
|---|---|
| `APP_DOMAIN=` | `tvoj-domen.rs`, bez `https://` i bez `/` |
| `TLS_EMAIL=` | tvoja adresa za obaveštenja o sertifikatu |
| `PRIVACY_CONTROLLER_NAME=` | ko odgovara za podatke, pod navodnicima: `"Ime Prezime"` (javno na `/privacy`) |
| `PRIVACY_CONTACT_EMAIL=` | adresa za pitanja o podacima (javna) |
| `MAIL_HOST=` do `MAIL_DAILY_LIMIT=` | vrednosti iz koraka 9, ili sve ostavi prazno (`MAIL_PORT` i `MAIL_DAILY_LIMIT` tada mogu da ostanu kakvi jesu) |

Sačuvaj sa `Ctrl+O`, Enter, i izađi sa `Ctrl+X`. Provera da ništa obavezno ne nedostaje:

```bash
docker compose config --quiet && echo ispravno
docker compose config --services
```

**Uspeh:** ispiše `ispravno`, pa spisak `db`, `api`, `web`, `caddy` (i `backup`, sa kopijama).
Redosled nije bitan. Ako `caddy` nedostaje, nema reda `COMPOSE_FILE`. Ako ispiše `Postavi ...`, taj
red u `.env` je prazan: otvori `nano .env` i popuni ga.

**Sačuvaj kopiju celog fajla u menadžer lozinki** (ispiši ga sa `cat .env`). Kopije baze ga ne
sadrže, a bez `RESTIC_PASSWORD` ni ti ne možeš da pročitaš kopije.

## 12. Gradnja i oslobađanje portova 80 i 443

**Prvo izgradi aplikaciju.** Postojeći sajt za to vreme i dalje radi. Gradnja preuzima slike i
pakete i traje nekoliko minuta; ne prekidaj je.

**SERVER**

```bash
cd ~/strengthplanner
docker compose build
docker compose pull db caddy
```

**Tek sada oslobodi portove**, neposredno pre pokretanja. Aplikacija ima sopstveni web server
(Caddy) kom trebaju portovi 80 i 443. Ako server već služi neki sajt ili HTTPS sertifikat, nešto
ih zauzima i mora da se zaustavi. **Zaustavlja se, ne briše**: sve može da se vrati. Sajt koji je
tu radio prestaje da se prikazuje, pa se prvo dogovori sa vlasnikom. Ako odustaneš pre nego što
aplikacija proradi, vrati ga naredbom iz kolone „Vraćanje“.

**SERVER**

```bash
sudo ss -tlnp | grep -E ':(80|443)\s'
```

Ako ne ispisuje ništa, idi na korak 13. Inače, u `users:(("...` piše ko sluša:

| Piše | Zaustavljanje | Vraćanje |
|---|---|---|
| `nginx` | `sudo systemctl disable --now nginx` | `sudo systemctl enable --now nginx` |
| `apache2` | `sudo systemctl disable --now apache2` | `sudo systemctl enable --now apache2` |
| `caddy` | `sudo systemctl disable --now caddy` | `sudo systemctl enable --now caddy` |
| `docker-proxy` | vidi ispod | vidi ispod |
| nešto drugo | stani i pitaj šta je to | |

Za `docker-proxy`: `docker ps` pokazuje koji kontejner drži port (kolona `PORTS`). Zaustavi ga bez
brisanja, umesto `IME` upiši njegovo ime:

```bash
sudo docker update --restart=no IME
sudo docker stop IME
```

Vraćanje: `sudo docker update --restart=unless-stopped IME` i `sudo docker start IME`.

Ako je postojeći sertifikat obnavljao `certbot`, zaustavi i to, jer ume sam da pokrene stari web
server. Pogledaj da li postoji i kako se zove:

```bash
systemctl list-timers --all --no-pager | grep -i certbot
```

- `certbot.timer`: `sudo systemctl disable --now certbot.timer` (vraćanje:
  `sudo systemctl enable --now certbot.timer`).
- `snap.certbot.renew.timer`: `sudo snap disable certbot` (vraćanje: `sudo snap enable certbot`).
- Nema ispisa: nastavi.

Proveri ponovo, i posle restarta servera:

```bash
sudo ss -tlnp | grep -E ':(80|443)\s'
```

**Uspeh:** nema ispisa.

## 13. Prvo pokretanje

Pre ovoga mora da bude: domen pokazuje na server (korak 8), portovi 80 i 443 slobodni (korak 12) i
zid propušta 80 i 443 (korak 1).

**SERVER**

```bash
cd ~/strengthplanner
docker compose up -d
```

Završava se redovima `Started` (ili `Healthy`) za kontejnere.

```bash
docker compose ps
```

**Uspeh:** `db`, `api`, `web` i `caddy` (i `backup`, ako je uključen) imaju status `Up`.

```bash
docker compose logs api --tail 30
docker compose logs caddy --tail 40
```

**Uspeh:** u zapisima API-ja je `Application started`, a u zapisima Caddy-ja
`certificate obtained successfully` (ume da potraje minut).

Sa kopijama, na novoj instalaciji `docker compose logs backup` kaže da baza još nema nijedan nalog.
To je očekivano.

## 14. Provere

**RAČUNAR**

```powershell
curl.exe -I http://tvoj-domen.rs
```

```powershell
curl.exe -I https://tvoj-domen.rs
```

Prva naredba daje preusmeravanje na `https://`, a druga `200` i red `Strict-Transport-Security`.

**PREGLEDAČ**

- Otvori `https://tvoj-domen.rs` i pročitaj ceo tekst na `/privacy`.
- **Bez pošte:** napravi nalog; odmah si prijavljen.
- **Sa poštom:** prvo pošalji probnu poruku (naredba ispod), pa napravi nalog, otvori link iz poruke,
  potvrdi adresu lozinkom i na kraju zatraži novu lozinku preko „Zaboravljena lozinka?“. Pogledaj i
  neželjenu poštu. Svaki link mora da vodi pravo na tvoj domen.
- Na telefonu instaliraj aplikaciju (meni pregledača → dodaj na početni ekran) i postavi sliku
  profila snimljenu telefonom.

**SERVER** — sa poštom, probna poruka (umesto `adresa@primer.rs` upiši svoju):

```bash
cd ~/strengthplanner
docker compose run --rm --no-deps api send-test-mail adresa@primer.rs
```

**Uspeh:** ispiše `Servis je prihvatio poruku`, poruka stigne (sa logom i dugmetom, kao prave poruke) i
dugme vodi na adresu koja piše ispod njega, `https://tvoj-domen.rs/privacy#provera=ceo-link`. Proveri to
dodirom na dugme ili držanjem prsta na njemu. Ako vodi na adresu servisa za poštu, uključeno je
praćenje klikova: isključi ga pre nego što iko napravi nalog. Napis „Vodi na ...“ u pravim porukama
prikazuje podešenu adresu, ne ono što servis uradi sa linkom. Ako ispiše `Poruka nije poslata`, iza
toga piše šta je server odgovorio (vidi „Kada nešto ne radi“).

**SERVER** — sa kopijama, tek pošto postoji bar jedan nalog:

```bash
cd ~/strengthplanner
docker compose run --rm backup backup.sh
docker compose run --rm backup verify.sh
```

**Uspeh:** `Kopija je sačuvana` i `Proba vraćanja uspela`.

## 15. Posle puštanja i nove verzije

- **Nova verzija** (posle spajanja izmena u `main`; server se ne ažurira sam). Sa kopijama prva
  naredba čuva stanje pre izmene; bez kopija je preskoči.

  ```bash
  cd ~/strengthplanner
  docker compose run --rm backup backup.sh keep
  git pull
  # Jednom, za verziju sa odjavom posle 1 sata (vidi tačku ispod); bez efekta kada nema šta da promeni.
  sed -i 's|^JWT_EXPIRY_MINUTES=60$|JWT_EXPIRY_MINUTES=15|' .env
  sed -i '/^JWT_REFRESH_EXPIRY_DAYS=/d' .env
  docker compose pull db caddy
  docker compose build --pull
  docker compose up -d
  ```

  Posle toga stare slike briše `docker image prune`. Kopiju napravljenu sa `keep` obriši najkasnije
  za 30 dana ([Politika privatnosti](deployment-security.md#politika-privatnosti)).
- **Zašto dve `sed` linije u bloku iznad** (verzija sa odjavom posle 1 sata, `features/idle-sign-out.md`): `.env`
  napravljen pre nje ima `JWT_EXPIRY_MINUTES=60` i `JWT_REFRESH_EXPIRY_DAYS=30`. Prvi bi zadržao pristupni token od
  sat vremena umesto 15 minuta, a drugi se više ne čita. API se pokreće i bez ispravke, ali odbija da krene ako je
  prijava na serveru kraća od 60 minuta + trajanje pristupnog tokena. Posle ažuriranja proveri:

  ```bash
  grep '^JWT_EXPIRY_MINUTES\|^JWT_REFRESH' .env
  docker compose ps api
  ```

  Očekuje se samo `JWT_EXPIRY_MINUTES=15` (bez `JWT_REFRESH_IDLE_MINUTES` važi podrazumevana vrednost) i `api` koji
  radi. Ako je `JWT_EXPIRY_MINUTES` imao neku drugu vrednost iznad 15, postavi ga na 15 sa `nano .env`. Ako je
  `docker compose up -d` već pokrenut sa starim `.env`, posle ispravke ga pokreni ponovo. Ako `api` ne radi,
  `docker compose logs api --tail 20` kaže koji rok ne valja.
- **Jednom mesečno** ažuriraj server; automatske nadogradnje ne obuhvataju Docker i ne restartuju
  mašinu. Posle restarta kontejneri se podižu sami.

  ```bash
  sudo apt update && sudo apt upgrade
  test -f /var/run/reboot-required && sudo reboot
  ```

- **Kopije dodate kasnije:** uradi korak 10, pa `nano .env` i u postojeći red `COMPOSE_FILE` na
  kraj dopiši `:docker-compose.backup.yml`. `RESTIC_PASSWORD` je već upisana; ne pravi novu. Zatim
  `docker compose up -d --build`, `docker compose logs backup`, i obe provere iz koraka 14.
  Politika privatnosti od tada sama navodi kopije. Ako već ima korisnika, promeni i
  `PrivacyPolicy.Version` i javi im.
- **Pošta dodata kasnije:** uradi korak 9, popuni redove `MAIL_` u `.env` (ako `.env` nema redove
  `MAIL_DATA_LOCATION` i `MAIL_DAILY_LIMIT`, dodaj ih), pa probnu poruku iz koraka 14,
  `docker compose up -d` i `docker compose logs api --tail 30`.
- **Nadzor sajta:** bez ovoga niko ne primeti da je sajt pao. `https://tvoj-domen.rs/api/health` odgovara bez
  naloga: `200` i `{"status":"ok"}` dok sajt i baza rade, `503` ako baza nije dostupna. Servis koji ga proverava
  šalje poruku kad odgovor izostane. Primer sa UptimeRobot-om (besplatan nivo, provera na 5 minuta; nazivi polja na njihovom sajtu mogu da se razlikuju, ovo nije proveravano na njemu):
  1. Napravi nalog na uptimerobot.com, pa **Add New Monitor**.
  2. **Monitor Type:** HTTP(s). **URL:** `https://tvoj-domen.rs/api/health`. **Monitoring Interval:** 5 minuta.
  3. Besplatan nivo može da pita sa HEAD umesto sa GET; sajt odgovara na oba, pa ništa ne treba menjati. Ako servis nudi
     izbor metode, GET je u redu. Provera reči `ok` u odgovoru je poseban tip monitora (Keyword) i nije potrebna.
  4. **Alert Contacts:** tvoja email adresa. Servis dobija samo javni URL, nikakve podatke korisnika.
  5. Proveri: sačekaj prvu proveru (zelen status), pa privremeno zaustavi sajt (`docker compose stop web`) i vidi da
     stiže upozorenje; `docker compose start web` ga vraća. Upozorenje stiže posle sledeće provere, a servis ume prvo da
     ponovi pokušaj, pa to može da potraje i desetak minuta.

  Kad stigne alarm, prvo `docker compose ps` i `docker compose logs api --tail 50`. `503` znači da `api` radi, a baza
  ne (`docker compose logs db`); bez odgovora ili `502` znači da `api`, `web` ili `caddy` ne rade.
- **Nadzor kopija:** napravi proveru koja javlja kada javljanje izostane (na primer
  Healthchecks.io) sa periodom od jednog dana, njenu adresu upiši u `BACKUP_PING_URL` u `.env`, pa
  `docker compose up -d`.
- **Obaveze oko podataka korisnika:**
  [Politika privatnosti](deployment-security.md#politika-privatnosti).

## Kada nešto ne radi

Prvo pogledaj zapise: `docker compose ps` i `docker compose logs api --tail 50` (umesto `api` i
`caddy`, `web`, `db`, `backup`).

| Poruka ili pojava | Uzrok i šta uraditi |
|---|---|
| `port is already allocated` ili `address already in use` | poruka navodi port: za 80 i 443 korak 12, za 5000 `API_PORT` u `.env` (korak 11) |
| `Postavi ...` pri `docker compose` | prazan red u `.env`: `nano .env` i popuni ga (korak 11) |
| `api` se stalno restartuje | `docker compose logs api` kaže koja postavka fali (na primer napola popunjena pošta) |
| `password authentication failed` | lozinka baze promenjena posle prvog pokretanja; vrati prvobitnu iz menadžera lozinki |
| Caddy: `challenge failed` | domen ne pokazuje na server, postoji AAAA zapis ili zid ne propušta 80 i 443: koraci 1 i 8 |
| Pregledač upozorava na sertifikat | sertifikat još nije izdat; pogledaj zapise Caddy-ja |
| `502 Bad Gateway` odmah po pokretanju | API se još podiže; sačekaj pola minuta |
| `permission denied ... docker.sock` | korisnik nije u grupi `docker`, ili se nisi prijavio ponovo: korak 6 |
| Poruka ne stiže | `docker compose logs api` i probna poruka iz koraka 14; pogledaj neželjenu poštu i spisak poslatih poruka u servisu |
| `AuthenticationException` pri slanju | pogrešan `MAIL_USER` ili `MAIL_PASSWORD` (za Resend je korisnik reč `resend`) |
| `SenderNotAccepted` ili `MessageNotAccepted` pri slanju | najčešće domen iz `MAIL_FROM` nije potvrđen kod servisa ili je adresa van tog domena; servis ume da odbije i iz drugog razloga, a probna poruka iz koraka 14 ispisuje njegov tekst |
| `because of the sending limits (DailyLimit)` | potrošen je `MAIL_DAILY_LIMIT`, ili je ostala samo njegova poslednja četvrtina (sa 9 poslednje 2 poruke, sa 90 poslednje 22), a taj nalog je u poslednja 24 sata već dobio poruku: ostatak je samo za naloge koji nisu. Sačekaj, ili povećaj granicu ako plan to dozvoljava i prihvataš trošak |
| Korisnik ne može da potvrdi adresu jer poruka ne stiže | [oslobodi samo taj nalog](#jedan-nalog-bez-potvrde-adrese) |
| Kopija ne uspeva | proveri `secrets/backup-ssh/config` i ključ: korak 10 |
| `git pull` ili `git clone` traži lozinku ili kaže `Permission denied (publickey)` | deploy ključ nije dodat ili se ne koristi: korak 7 |

### Jedan nalog bez potvrde adrese

Radi ovo samo kada si proverio da adresa pripada osobi koja te pita (na primer piše ti sa nje).
Nalog tada više ne traži potvrdu, pa se korisnik prijavljuje lozinkom i čišćenje ga ne briše. Ostali
nalozi i registracije i dalje traže potvrdu. Ne isključuj poštu zbog jednog korisnika: dok je
isključena, svaki nov nalog zauvek ostaje bez potvrde, i onaj sa tuđom adresom.

**SERVER** — umesto `adresa@primer.rs` upiši adresu naloga:

```bash
cd ~/strengthplanner
docker compose exec -T db sh -c 'psql -U "$APP_DB_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 -v email="$0"' adresa@primer.rs < deploy/skip-email-confirmation.sql
```

**Uspeh:** ispiše `UPDATE 1`. `UPDATE 0` znači da nalog sa tom adresom ne postoji ili potvrdu ne
čeka.

`docker compose down -v` **briše bazu**. Ne koristi ga na serveru sa korisnicima.

## Dodatak A: nov server

**RAČUNAR** — napravi ključ (`ssh-keygen -t ed25519`) i ispiši javni deo:

```powershell
Get-Content $env:USERPROFILE\.ssh\id_ed25519.pub
```

**PREGLEDAČ** — redom:

1. **Security → SSH Keys → Add SSH Key**, nalepi taj red. Ključ mora da postoji pre pravljenja
   servera.
2. **Firewalls → Create Firewall** sa pravilima iz koraka 1.
3. **Servers → Add server:** lokacija u EU; image **Ubuntu 24.04**; tip x86 sa 4 GB (na primer CX23
   ili CPX22; šta se može poručiti i cena vide se u konzoli); javni IPv4 i IPv6 mogu da ostanu;
   štikliraj svoj ključ i zid; **Backups ne uključuj**.
4. Zapiši IPv4 adresu.

Zatim idi redom od koraka 2. Prijava traži lozinku ključa, a ne root lozinku. U koraku 4 idi na 4B,
bez slanja ključa i bez promene root lozinke: ključ je već na serveru, pa nalog `deploy` dobija
kopiju root fajla:

```bash
adduser deploy
usermod -aG sudo deploy
install -d -m 700 -o deploy -g deploy /home/deploy/.ssh
install -m 600 -o deploy -g deploy /root/.ssh/authorized_keys /home/deploy/.ssh/authorized_keys
```

## Dodatak B: tuđ projekat i tuđ server

Vlasnik te dodaje u projekat: **Security → Members → Add Member**. Ne moraš da budeš Hetzner kupac.

| Uloga | Šta ti treba |
|---|---|
| **Member** | server, zaštitni zid i Storage Box; DNS zonu ne može da napravi |
| **Admin** | sve to i DNS zone u Hetzner-u, uz upravljanje članovima |
| **Restricted** | nije dovoljna: ne može da napravi server |

Dogovorite se:

- **Računi idu vlasniku projekta**, za sve u njemu. Server se naplaćuje dok postoji.
- **Vlasnik ima tehnički pristup podacima:** iz konzole može da resetuje root lozinku, pokrene
  rescue režim ili napravi snapshot diska. Politika privatnosti navodi tebe kao odgovornog za
  podatke i Hetzner kao mesto čuvanja.
- **Ugovor o obradi podataka (DPA)** sa Hetzner-om zaključuje onaj čiji je nalog, na
  <https://accounts.hetzner.com/account/dpa>. Ovo nije pravni savet.
- Smeš li da zaustaviš ono što na serveru radi, menjaš zid, DNS i prijavu.

## Izvori

- Hetzner: [uloge i članovi](https://docs.hetzner.com/cloud/general/faq/),
  [zaštitni zid](https://docs.hetzner.com/cloud/firewalls/getting-started/creating-a-firewall/),
  [server](https://docs.hetzner.com/cloud/servers/getting-started/creating-a-server),
  [Storage Box](https://docs.hetzner.com/storage/storage-box/getting-started/creating-a-storage-box/),
  [snapshot-ovi](https://docs.hetzner.com/storage/storage-box/snapshots),
  [DNS](https://docs.hetzner.com/networking/dns/getting-started/creating-a-zone),
  [obrada podataka](https://docs.hetzner.com/general/company-and-policy/data-protection-at-hetzner/)
- [Ubuntu: SSH](https://ubuntu.com/server/docs/how-to/security/openssh-server/),
  [automatske nadogradnje](https://documentation.ubuntu.com/security/security-updates/),
  [Docker](https://docs.docker.com/engine/install/ubuntu/)
- GitHub: [deploy ključevi](https://docs.github.com/en/authentication/connecting-to-github-with-ssh/managing-deploy-keys)
- Resend: [SMTP](https://resend.com/docs/send-with-smtp),
  [ograničenja](https://resend.com/docs/knowledge-base/account-quotas-and-limits),
  [praćenje](https://resend.com/docs/dashboard/domains/tracking),
  [gde su podaci](https://resend.com/security/gdpr)
- Hetzner DNS: [dodavanje zapisa](https://docs.hetzner.com/networking/dns/getting-started/adding-records/),
  [imena zapisa](https://docs.hetzner.com/networking/dns/faq/records/),
  [TXT](https://docs.hetzner.com/networking/dns/record-types/txt-record/)
- Scaleway: [počinjanje](https://www.scaleway.com/en/docs/transactional-email/quickstart/),
  [SMTP](https://www.scaleway.com/en/docs/transactional-email/reference-content/smtp-configuration/),
  [dozvole](https://www.scaleway.com/en/docs/iam/reference-content/permission-sets/)
- [Brevo, o praćenju](https://community.brevo.com/t/no-way-to-disable-by-option-tracking-in-transactional-e-mail/201?page=2),
  [Mailjet, praćenje](https://documentation.mailjet.com/hc/en-us/articles/51109335532571-Email-Tracking-Pixels-and-Consent-CNIL-and-Garante-Guidance)
