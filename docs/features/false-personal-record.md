# Lažan rekord (G2)

## Problem

Iz izveštaja o testiranju: Seated Leg Curl 40 kg × 7 dobio je oznaku rekorda (PR), iako je ista serija
već bila upisana.

Uzrok: Epley čita 40 kg × 7 kao 49,333… kg, a zapis maksimuma u bazi ima dve decimale (kolona
`numeric(6,2)`), pa je sačuvano 49,33. Završetak treninga je poredio **neokrugljenu** procenu sa
**sačuvanom** vrednošću, pa je ista serija ponovljena nedelju dana kasnije „tukla“ samu sebe za tri
hiljadita dela kilograma.

Izmereno preko svih serija iz kojih se procena čita (2,5–300 kg na 2,5 kg, 1–12 ponavljanja, RIR 0–3):
staro poređenje je označavalo **1.656 od 5.760 kombinacija (28,75%)** kao rekord protiv same sebe.
Izveštaj je na svom gridu izmerio 28% (1.291 od 4.608). Broj je zakucan u test (`PersonalRecordTests`).
Deo dolazi od toga što C# `decimal` beskonačan razlomak n/30 zaokružuje naviše: 60 kg × 5 se čita kao
70,000…0002, a to je iznad sačuvanih 70,00. Prvi broj u ovoj belešci (1.700 od 5.760, 29,5%) bio je
izračunat u Python-u i bio je pogrešan; pregled ga je izmerio na pravom kodu.

## Rešenje

`Domain/Algorithms/PersonalRecord.cs`:

- `AsStored` zaokružuje procenu kao kolona: na dve decimale, polovinu od nule, kao što PostgreSQL
  zaokružuje `numeric` (`TrainingConstants.OneRepMaxDecimals`).
- `IsNew` poredi obe strane na toj preciznosti. Prva procena vežbe i dalje nije rekord, jer nema šta da
  obori.

Završetak treninga (`SessionOutcomes`) i procena iz test-serije (`OneRepMaxService`) sada **upisuju**
zaokruženu vrednost. Do sada je zaokruživala baza, tiho, pri upisu.

**Druga vrata, nađena u pregledu.** Test-serija vežbe sa telesnom masom računala je ukupno opterećenje
od neokrugljenog dela tela (`masa × udeo`), a upisana serija čuva deo zaokružen na dve decimale
(`BodyweightLoad.PortionKg`). Pri 70,5 kg i udelu 0,85 (Split Squat) deo je 59,925: test-serija 0 × 2
davala je 63,92, a ista serija na treningu 63,93, pa bi je trening proglasio rekordom. Test-serija sada
računa deo tela istom funkcijom kao upisana serija, pa ista serija daje istu procenu na oba puta.

## Provera

- `PersonalRecordTests`:
  - prijavljeni slučaj;
  - grid: nijedna serija nije rekord protiv same sebe, a test zakucava i koliko bi ih staro pravilo
    označilo (1.656 od 5.760), pa grid sigurno dotiče kvar;
  - jedno ponavljanje više jeste rekord;
  - najmanja sačuvana razlika (0,01) se broji;
  - zaokruživanje polovine.
- `OneRepMaxServiceTests`: test-serija 40 kg × 7 se upisuje kao 49,33; test-serija Split Squat 0 × 2
  pri 70,5 kg daje istu procenu kao ista upisana serija.
- `SessionCompletionTests`: trening sa 100 kg × 12 uz RIR 1 (143,333 kg) posle sačuvanih 143,33 od
  prošle nedelje → nije rekord, a upisana procena je 143,33. Test sklop (SQLite) decimalu čuva tačno, pa
  bi stari kod tamo upisao 143,333…; zato test proverava upisanu vrednost, a ne samo poređenje.
- **Revert merenja:**

  | Vraćeno | Pada |
  | --- | --- |
  | Stari `SessionOutcomes` (sirova procena, bez zaokruživanja) | 1 |
  | `IsNew` poredi sirovu procenu | 3 |
  | Test-serija upisuje sirovu procenu | 2 |
  | Test-serija računa neokrugljen deo tela | 1 |

- **Uživo** (lokalni API i web, test nalog): Bench Press 2,5 kg × 8 uz RIR 2 (procena 3,333) završen u
  prvoj nedelji, pa ista serija u drugoj. Rezime druge nedelje: „e1RM 3,3 kg, Sledeće 2,5 kg“, bez
  oznake „PR“; u bazi su oba zapisa 3,33. Stari kod bi u drugoj nedelji poredio 3,333 sa 3,33 i dao
  rekord.
