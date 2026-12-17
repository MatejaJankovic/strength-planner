# Lažan rekord (G2)

## Problem

Iz izveštaja o testiranju: Seated Leg Curl 40 kg × 7 dobio je oznaku rekorda (PR), iako je ista serija
već bila upisana.

Uzrok: Epley čita 40 kg × 7 kao 49,333… kg, a zapis maksimuma u bazi ima dve decimale (kolona
`numeric(6,2)`), pa je sačuvano 49,33. Završetak treninga je poredio **neokrugljenu** procenu sa
**sačuvanom** vrednošću, pa je ista serija ponovljena nedelju dana kasnije „tukla“ samu sebe za tri
hiljadita dela kilograma.

Izmereno preko svih serija iz kojih se procena čita (2,5–300 kg na 2,5 kg, 1–12 ponavljanja, RIR 0–3):
staro poređenje je označavalo **1.700 od 5.760 kombinacija (29,5%)** kao rekord protiv same sebe. Izveštaj
je na svom gridu izmerio 28% (1.291 od 4.608).

## Rešenje

`Domain/Algorithms/PersonalRecord.cs`:

- `AsStored` zaokružuje procenu kao kolona: na dve decimale, polovinu od nule, kao što PostgreSQL
  zaokružuje `numeric` (`TrainingConstants.OneRepMaxDecimals`).
- `IsNew` poredi obe strane na toj preciznosti. Prva procena vežbe i dalje nije rekord, jer nema šta da
  obori.

Završetak treninga (`SessionOutcomes`) i procena iz test-serije (`OneRepMaxService`) sada **upisuju**
zaokruženu vrednost. Baza i poređenje u memoriji tako ne mogu da se razlikuju. Do sada je to radila
baza, tiho, pri upisu.

## Provera

- `PersonalRecordTests`:
  - prijavljeni slučaj;
  - grid: nijedna serija nije rekord protiv same sebe, a test proverava i da grid stvarno dotiče
    kvar (više od desetine slučajeva bi staro pravilo označilo);
  - jedno ponavljanje više jeste rekord;
  - najmanja sačuvana razlika (0,01) se broji;
  - zaokruživanje polovine.
- `SessionCompletionTests`: trening sa 100 kg × 12 uz RIR 1 (143,333 kg) posle sačuvanih 143,33 od
  prošle nedelje → nije rekord, a upisana procena je 143,33. Test sklop (SQLite) decimalu čuva tačno, pa
  bi stari kod tamo upisao 143,333…; zato test proverava upisanu vrednost, a ne samo poređenje.
- **Revert merenja:**

  | Vraćeno | Pada |
  | --- | --- |
  | Stari `SessionOutcomes` (sirova procena, bez zaokruživanja) | 1 |
  | `IsNew` poredi sirovu procenu | 3 |

- Ništa se ne menja na ekranu osim toga da oznaka rekorda više ne stoji tamo gde rekorda nema, pa
  provera kroz pregledač nije rađena. Rezime prikazuje `E1Rm` koji je sada zaokružen na dve decimale,
  isto kao zapis koji se iz njega pravi.
