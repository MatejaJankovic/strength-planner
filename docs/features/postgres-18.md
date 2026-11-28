# PostgreSQL 18 u isporuci

## Problem

Docker postavka je koristila PostgreSQL 16, a razvoj radi na 18. Glavna verzija baze menja se
lako samo dok server nema podatke: posle toga traži prenos.

## Rešenje

- `db`, servis za rezervne kopije i probni SSH server testa kopija koriste `postgres:18`.
- Volumen baze montira se na `/var/lib/postgresql`, a podaci su u `18/docker`. Tako traži
  zvanični imidž od verzije 18; na starom mestu odbija da krene.
- U servisu za kopije to isto mesto je `tmpfs`, pa imidž ne pravi neimenovan volumen, a prepis
  SSH ključa u matičnom folderu ostaje samo u memoriji.
- Provera zdravlja baze pita preko TCP-a (`pg_isready -h 127.0.0.1`). Preko lokalnog soketa
  prijavljivala je spremnu bazu i dok init skripte još rade (izmereno na 16 i na 18), pa su API
  i `up --wait` mogli da krenu prerano.
- Postojeća instalacija na 16 se ne pokreće sama: uputstvo za prenos je u
  [`../deployment-security.md`](../deployment-security.md), „Prelazak sa verzije 16“.
- `*.dump` je u `.gitignore` i `.dockerignore`: dump pri prenosu nosi lične podatke.

## Provera

Na ovom računaru, na privremenom projektu:

- baza na 16 sa šemom iz migracija, nalogom i planom; nova postavka nad njenim volumenom ne
  kreće i ispisuje poruku iz uputstva;
- koraci iz uputstva, redom: isti broj redova i migracija, sve tabele i sekvence u vlasništvu
  aplikacijskog naloga; posle toga prijava, postojeći plan, nov plan i nova registracija rade;
- `backup.sh`, `verify.sh` i provere veza iz `restore.sh` na 18 daju iste ishode kao na 16;
  nove pozadinske veze (`io worker`) nemaju bazu, pa ih provera ne broji;
- ulazna skripta servisa za kopije prepisuje SSH ključ i u `tmpfs`, sa pravima 700 i 600.

Ceo ciklus sa API kontejnerom i SFTP-om (`scripts/test-backup.py`) pokreće CI.

## Šta je pregled našao

Uputstvo za prenos je pre brisanja starog volumena tražilo samo da dump postoji i da nije
prazan, a prekinut dump to ispunjava. Sada se ceo dump pročita pre brisanja
(`pg_restore -f /dev/null`): provereno, presečen i prazan fajl padaju, a spisak sadržaja
(`pg_restore -l`) presečen fajl propušta.

## Ograničenja

- Koraci prenosa su provereni na maloj probnoj bazi, ne na serveru.
- Sledeća glavna verzija opet traži prenos dumpom.
