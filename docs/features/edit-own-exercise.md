# Izmena i arhiviranje sopstvene vežbe

Izveštaj o testiranju: sopstvena vežba se mogla samo napraviti. Slovna greška u nazivu ili pogrešan mišić su ostajali
zauvek, a vežba koju više ne radiš se i dalje nudila na svakom ekranu.

## Šta je novo

Na ekranu Vežbe svaka sopstvena vežba ima **„Izmeni“** i **„Arhiviraj“**. Arhivirane stoje u svom spisku na dnu, sa
„Vrati“. Vežbe iz kataloga su zajedničke i nemaju ta dugmad; server za njih i za tuđe vežbe odgovara isto (404).

## Zašto arhiviranje, a ne brisanje

Vežbu čitaju odrađene serije, planovi, šabloni i zapisi maksimuma. Brisanje bi odnelo istoriju ili ostavilo redove bez
naziva. Kolona `Exercises.IsArchived` samo sklanja vežbu iz ponude:

- dodavanje vežbe u blok i zamena vežbe je ne nude, a server je i odbija ako zahtev ipak stigne;
- editor šablona i dodavanje maksimuma je ne nude;
- jedan izuzetak: ako je vežba danas zamenjena drugom, i dalje može da se vrati na svoje mesto, jer je ona vežba bloka.

Naziv ostaje zauzet, pa poruka pri pravljenju nove kaže da je vežba arhivirana i da može da se vrati.

## Zašto tip ne može uvek da se promeni

Tip bira opseg ponavljanja i njegovu gornju granicu (12 za složenu, 20 za izolaciju), a „Bodyweight“ kaže da se radi bez
tereta. Plan i šablon nose brojeve propisane po starom odgovoru, pa bi promena ostavila izolaciju 10-20 zapisanu kao
složenu. Zato se tip menja samo dok vežba nije ni u jednom planu ili šablonu; server to proverava pod bravom naloga, a ekran
polje zaključa i kaže zašto. Vežba koju je zamena za jedan trening sklonila se računa kao da je u planu.

Mišići se menjaju uvek. Volumen se čita iz trenutnih udela, pa se i stare nedelje broje po novim; forma to kaže pre
čuvanja. Naučene granice volumena se ne vraćaju unazad.

## Sitno

- Sopstveni korak opterećenja preživljava promenu opreme, osim ako je sada jednak podrazumevanom.
- Spisak se na ovom ekranu uvek čita sa servera, jer to da li je vežba u planu menjaju drugi ekrani.

## Testovi

Server: `OwnExerciseTests` (8), i po jedan u testovima za dodavanje i zamenu vežbe. Klijent: katalog (7), naziv (1), editor
šablona (1), maksimumi (1). Migracija `AddExerciseArchiving` samo dodaje kolonu sa `false`.
