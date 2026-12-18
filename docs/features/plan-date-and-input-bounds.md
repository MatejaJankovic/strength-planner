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
- Server ostavlja još jedan dan sa svake strane (`ZoneToleranceDays`). Čarobnjak meri godinu od lifterovog
  dana, a server od UTC dana, i u 00:30 u Beogradu server je još na jučerašnjem. Bez tog dana čarobnjak bi
  ponudio poslednji dozvoljeni datum, a server ga odbio sa opštom porukom „Blok nije mogao da se napravi.“
  Svaka vremenska zona je najviše dan daleko od UTC-a, pa server sada prima sve što čarobnjak ponudi. Isto
  tako, 29. februar godinu dana dalje je 28. februar na obe strane (u JS-u bi `new Date` prešao u 1. mart).
  Pregled je našao oba slučaja.
- Tri mesta su pravila plan sa fiksnim datumom: dva servisna testa (9. 11. 2026) i CI skripta rezervnih
  kopija (`scripts/test-backup.py`, 5. 1. 2026). Skripta bi počela da pada već 6. januara 2027, testovi u
  novembru 2027. Sva tri sada koriste današnji dan. Skriptu je našao pregled.

## G10: početni datum po UTC-u

**Šta se dešavalo.** Čarobnjak je podrazumevani početak računao sa `new Date().toISOString()`, što je UTC
datum: između ponoći i 1 h (leti 2 h) nudio je jučerašnji dan.

**Sada.** `localIsoDate()` daje današnji dan po lokalnom kalendaru. Test čarobnjaka proverava da je
podrazumevani početak današnji lokalni dan, ali na starom kodu pada samo između ponoći i 1 h. Prva verzija
testa pomoćne funkcije koristila je pravi `Date` u 00:30, a to u UTC-u (gde CI radi) ne razlikuje lokalni i
UTC dan, pa bi na CI-ju prošla i na starom kodu (našao pregled). Sada test daje objekat čiji je lokalni dan
17. decembar a UTC 16., pa pada u svakoj zoni.

## G11: 9999 kg

**Šta se dešavalo.** API je prihvatao opterećenje do 9999 kg (test-serija, upis i izmena serije, ručno unet
maksimum). Procena iz takve serije (do 1,5 puta opterećenje po Epley-u, uz granice od 12 ponavljanja i RIR
3) prelazila je kolonu `numeric(6,2)` (najviše 9999,99) i odgovor je bio 500. Izveštaj je to našao za
test-seriju; ista granica je stajala i na upisu serije, a procena iz nje se pravi pri završetku treninga.

**Sada.** `TrainingConstants.MaxLoadKg = 1000` na sva četiri mesta. Najveća procena koju granice dozvoljavaju
(1.000 kg plus 400 kg telesne mase, pri 12 ponavljanja i RIR 3) je 2.100 kg, daleko ispod kolone. Test
proverava da sva četiri `[Range]` nose istu granicu kao konstanta, i da bi stara granica prešla kolonu.
Ekran za maksimume ne dozvoljava više od 500 kg, ali dugme „+“ na ekranu treninga nije imalo gornju granicu
(pregled je to našao, a ova beleška je tvrdila suprotno). Sada staje na 1.000 kg, da ekran ne napravi
seriju koju server odbija.

## Provera

- Server 2306 → 2326, klijent 745 → 755; `npm run build` prolazi.
- **Revert merenja:**

  | Vraćeno | Pada |
  | --- | --- |
  | Servis bez provere datuma | 1 |
  | Upis serije opet do 9999 kg | 1 |
  | Stari čarobnjak plana | 1 (G5; G10 drži test pomoćne funkcije, vidi gore) |
  | `localIsoDate` preko `toISOString()` | 1 u UTC-u, kao na CI-ju (2 na računaru u Srbiji) |
  | Server bez dana tolerancije | 8 (dva reda granice i šest slučajeva iz drugih zona) |
  | Čarobnjak bez 29. februara → 28. | 1 |
  | Dugme „+“ bez gornje granice | 1 |

- **Uživo** (lokalni API i web, test nalog):
  - API: test-serija 9999 kg → 400 (ranije 500); 1000 kg × 12 uz RIR 3 → 201, procena 1.500 kg (probni zapis
    posle obrisan); plan sa početkom 0001-01-01 → 400;
  - čarobnjak: podrazumevani početak 2026-12-17 (lokalni dan); prazan datum → „Izaberi datum početka
    plana.“ i ugašeno dugme; 0001-01-01 → poruka o godini dana i ugašeno dugme.
  - posle pregleda: plan sa početkom godinu dana i jedan dan od UTC danas → 201 (dan tolerancije), dan
    posle toga → 400; dugme „+“ na ekranu treninga (375 px) staje na 1.000 kg posle 399 pritisaka od
    2,5 kg i ostaje ugašeno.
