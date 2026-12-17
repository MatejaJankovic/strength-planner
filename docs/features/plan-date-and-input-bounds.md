# Datum plana i granice unosa (G5, G10, G11)

## G5: plan bez datuma, i plan iz godine 0001

**Šta se dešavalo.** Obrisan datum u čarobnjaku plana je stizao na server kao prazan string, a odgovor je bio
sirova poruka „The JSON value could not be converted to System.DateTime…“. Godina 0001 je prolazila, i plan
je pisao „od 1.1.0001.“.

**Sada:**
- Čarobnjak pre slanja kaže šta ne valja i gasi „Napravi plan“: „Izaberi datum početka plana.“ za prazno
  polje, „Plan može da počne najviše godinu dana pre ili posle današnjeg dana.“ za datum van opsega
  (`shared/local-date.ts`, `planStartProblem`).
- Server isto pravilo drži sam (`Domain/Algorithms/PlanStartDate.cs`): plan počinje najviše godinu dana pre
  ili posle današnjeg dana, inače 400. Godinu unazad, da se može upisati blok koji je već u toku; godinu
  unapred, da se može planirati sezona.
- Dva postojeća testa su pravila plan sa fiksnim datumom (9. 11. 2026). Sa pravilom „±1 godina od danas“
  oni bi počeli da padaju u novembru 2027, pa sada koriste današnji dan; ništa u njima ne zavisi od datuma.

## G10: početni datum po UTC-u

**Šta se dešavalo.** Čarobnjak je podrazumevani početak računao sa `new Date().toISOString()`, što je UTC
datum: između ponoći i 1 h (leti 2 h) nudio je jučerašnji dan.

**Sada.** `localIsoDate()` daje današnji dan po lokalnom kalendaru. Test pomoćne funkcije koristi 00:30
po lokalnom vremenu; test čarobnjaka proverava da podrazumevani početak jeste današnji lokalni dan, ali na
starom kodu pada samo između ponoći i 1 h, pa pravilo stvarno drži test pomoćne funkcije.

## G11: 9999 kg

**Šta se dešavalo.** API je prihvatao opterećenje do 9999 kg (test-serija, upis i izmena serije, ručno unet
maksimum). Procena iz takve serije (do 1,5 puta opterećenje po Epley-u, uz granice od 12 ponavljanja i RIR
3) prelazila je kolonu `numeric(6,2)` (najviše 9999,99) i odgovor je bio 500. Izveštaj je to našao za
test-seriju; ista granica je stajala i na upisu serije, a procena iz nje se pravi pri završetku treninga.

**Sada.** `TrainingConstants.MaxLoadKg = 1000` na sva četiri mesta. Najveća procena koju granice dozvoljavaju
(1.000 kg plus 400 kg telesne mase, pri 12 ponavljanja i RIR 3) je 2.100 kg, daleko ispod kolone. Test
proverava da sva četiri `[Range]` nose istu granicu kao konstanta, i da bi stara granica prešla kolonu.
Ekran ionako ne dozvoljava više od 500 kg.

## Provera

- Server 2306 → 2318, klijent 745 → 752; `npm run build` prolazi.
- **Revert merenja:**

  | Vraćeno | Pada |
  | --- | --- |
  | Servis bez provere datuma | 1 |
  | Upis serije opet do 9999 kg | 1 |
  | Stari čarobnjak plana | 1 (G5; G10 vidi samo test pomoćne funkcije, vidi gore) |

- **Uživo** (lokalni API i web, test nalog):
  - API: test-serija 9999 kg → 400 (ranije 500); 1000 kg × 12 uz RIR 3 → 201, procena 1.500 kg (probni zapis
    posle obrisan); plan sa početkom 0001-01-01 → 400;
  - čarobnjak: podrazumevani početak 2026-12-17 (lokalni dan); prazan datum → „Izaberi datum početka
    plana.“ i ugašeno dugme; 0001-01-01 → poruka o godini dana i ugašeno dugme.
