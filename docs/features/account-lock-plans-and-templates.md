# Plan i lični šabloni pod zaključavanjem naloga

## Problem

`AccountTrainingLock` (#146) je zaključavao nalog za radnje koje prepisuju trening. Ostala su tri mesta
koja isto čitaju pa upisuju na osnovu pročitanog, a bila su izvan njega; sva tri su zapisana kao poznata
posle pregleda #146 i #147:

- **Plan i šablon koji se briše.** Pravljenje plana proverava da li šablon postoji, a brisanje šablona proverava
  da li ga neki plan čeka. Svako je gledalo stanje koje ono drugo još nije promenilo, pa je plan mogao da izabere
  šablon u trenutku kad se briše. Blok bi tada večno čekao na šablon kojeg nema.
- **Granica od dvadeset šablona.** Proverava se brojanjem pa upisom; dva zahteva uporedo su oba brojala 19.
- **Brisanje plana tokom završetka treninga.** Završetak može da otvori sledeći blok upravo tog plana.

## Rešenje

`MacrocycleService.CreateAsync` i `DeleteAsync`, `CustomTemplateService.CreateAsync` i `DeleteAsync` otvaraju
transakciju i prvo zaključaju nalog, kao i ostale radnje. Sve što čitaju čitaju posle toga:

- pri pravljenju plana provera da li šablon postoji i pripada nalogu sada je iza zaključavanja;
- pri brisanju plana i šablona red se čita tek posle zaključavanja.

Izmena šablona (`UpdateAsync`) je ovde ostala samo pod zaključavanjem reda šablona (#147), jer tada nalog ne bi doneo
ništa. Od [izmene sopstvene vežbe](edit-own-exercise.md) uzima i nalog, pre reda šablona: tip vežbe sada može da se
promeni, a šablon opseg proverava po njemu.

**Brisanje naloga (`AccountEraser`) takođe zaključava nalog, prvo.** To je našao pregled i nije bilo u prvoj verziji:
eraser je brisao šablone pa nalog, a novo brisanje šablona drži nalog pa traži šablon. Dva zahteva istog naloga
(brisanje šablona i brisanje naloga) bi tada držala po jedan red koji onom drugom treba, i baza bi jedan prekinula
posle sekundu-dve. Pre ove izmene brisanje šablona nije držalo nalog, pa kruga nije bilo; uveli smo ga mi, i zatvorili
ga istim redosledom svuda (nalog, pa ostalo).

Jedna posledica: brisanje šablona koji je drugi zahtev obrisao pre njegovog zaključavanja sada je `NotFound`,
a ne `Conflict`. Drugi zahtev je završen pre nego što ovaj čita, pa nema zastarelog reda. Ekran na oba odgovora
kaže da je šablon već obrisan (#147), pa se korisniku ne menja ništa.

## Provera

- `AccountTrainingLockTests`: šest novih testova, po jedan za svaku radnju (plan: pravljenje, brisanje i popravka bloka
  pri čitanju; šablon: pravljenje i brisanje; brisanje naloga) i jedan za trku popravke sa novim planom. Zaključavanje mora biti prva naredba u transakciji i prva naredba uopšte;
  test pravljenja plana još traži da se provera šablona vidi kao upit posle zaključavanja.
- `Delete_OfATemplateDeletedMeanwhile`, koji je tvrdio `Conflict`, sada tvrdi `NotFound`. Putanja koja daje
  `Conflict` (upis ne nađe red) ostaje u kodu kao zaštita i ima svoj test, sa hvatanjem tek pri čuvanju
  (`Delete_OfATemplateDeletedBetweenTheReadAndTheSave_Conflicts`).
- Vraćanje na committed stablu, sva zaključavanja zamenjena praznim pozivom: padaju tačno ti testovi (vidi
  merenje ispod).
- Ceo server: 2130 testova prolazi.

## Poznata ograničenja

- **Uporedni zahtevi na PostgreSQL-u** izvedeni su 2. 12. 2026 kroz pokrenut API nad razvojnom bazom, sa probnim
  nalozima koji su posle obrisani (verzija sa #161 i #162; SQLite iz testova to ne pokazuje):
  - granica od 20 šablona: 30 uporednih pravljenja daje tačno 20 napravljenih i 10 odbijenih, i 20 šablona u bazi;
  - plan sa dva bloka, drugi na ličnom šablonu koji se u isto vreme briše, 30 rundi sa nasumičnim kašnjenjem svakog
    zahteva (0 do 150 ms): u 15 rundi je brisanje uspelo, a plan odbijen (nepoznat šablon), u 15 je plan uspeo, a
    brisanje odbijeno; nijednom oba, nijednom 500. Blok koji čeka red nikad ne ostaje na šablonu kojeg nema;
  - brisanje šablona uporedo sa brisanjem naloga, 4 runde: sve 204, bez zastoja. Sa kašnjenjem od nekoliko ms vremena
    je malo da se preklope, pa ovo nije dokaz za zastoj nego provera da nema greške u najčešćem preklapanju; redosled
    zaključavanja je proveren i testom (`ErasingAnAccount_LocksTheAccount_BeforeItDeletesAnything`).
  Prvi pokušaj sa planom od jednog bloka nije bio dokaz: prvi blok se generiše odmah i ne zavisi više od šablona, pa je
  "plan uspeo, šablon obrisan" tu ispravno; trka se vidi samo na bloku koji čeka.
- **Popravka bloka pri čitanju plana** (`EnsureCurrentBlockAsync`) sada takođe zaključava nalog, ali samo kada
  zaista popravlja (`RegenerateBlockAsync`), ne pri svakom čitanju. Zaključavanje je prvi upis, a uslovno
  preuzimanje bloka ide posle njega: ako je završetak treninga u međuvremenu sam otvorio blok, ili je nov plan povukao
  ovaj (`IsActive`), preuzimanje ništa ne nađe i popravka odustaje. Bez provere aktivnosti bi blok povučenog plana
  dobio aktivan mezociklus i ugasio mezociklus novog plana; to je pregled našao. Transakcija se potvrđuje i posle neuspele generacije, jer je preuzimanje (`GeneratedAt`)
  i ranije ostajalo upisano posle izuzetka iz generisanja; svaki drugi izuzetak sada poništava i preuzimanje, pa blok
  ostaje „planiran“ umesto „otkazan“. Test: `RepairingABlockOnRead_LocksTheAccount_BeforeItClaimsTheBlock`.
- `AccountTrainingLock.AcquireAsync` ne gleda broj izmenjenih redova: zahtev koji je čekao na nalog koji je u
  međuvremenu obrisan upisaće šablon bez vlasnika (šabloni nose goli Guid bez stranog ključa). Isto je bilo i pre.
- Pravljenje i brisanje plana i popravka bloka unutar tuđe transakcije (`CurrentTransaction` već otvoren) ne zaključava: tada
  zaključavanje mora da je uzeo pozivalac. Danas takvog pozivaoca nema (poziva ih samo kontroler).
