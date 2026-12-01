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

Izmena šablona (`UpdateAsync`) ostaje pod zaključavanjem reda samog šablona (#147) i ne uzima nalog: bila bi
dvostruko zaključavanje bez dobiti, a zastoja nema jer ona nikad ne traži red naloga.

Jedna posledica: brisanje šablona koji je drugi zahtev obrisao pre njegovog zaključavanja sada je `NotFound`,
a ne `Conflict`. Drugi zahtev je završen pre nego što ovaj čita, pa nema zastarelog reda. Ekran na oba odgovora
kaže da je šablon već obrisan (#147), pa se korisniku ne menja ništa.

## Provera

- `AccountTrainingLockTests`: četiri nova testa, po jedan za svaku radnju. Zaključavanje mora biti prva naredba u
  transakciji, a pre nje sme samo `SELECT` van nje.
- Vraćanje na committed stablu (četiri zaključavanja zamenjena praznim pozivom): padaju tačno ta četiri testa.
- `Delete_OfATemplateDeletedMeanwhile`, koji je tvrdio `Conflict`, sada tvrdi `NotFound`, uz obrazloženje.
- Ceo server: 2126 testova prolazi.

## Poznata ograničenja

- **Dva zahteva uporedo nisu izvršena na PostgreSQL-u.** SQLite iz testova to ne pokazuje, a ova izmena koristi
  isti mehanizam kao #146 (koji je tako proveren). Redosled zaključavanja je proveren čitanjem: brisanje šablona
  drži nalog pa traži šablon, izmena drži šablon i nikad ne traži nalog, pa kruga čekanja nema.
- Pravljenje i brisanje plana unutar tuđe transakcije (`CurrentTransaction` već otvoren) ne zaključava: tada
  zaključavanje mora da je uzeo pozivalac. Danas takvog pozivaoca nema (poziva ih samo kontroler).
