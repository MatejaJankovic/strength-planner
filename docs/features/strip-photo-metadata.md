# Slika profila bez metapodataka

Telefon u fotografiju upiše gde i kada je snimljena i kojim uređajem. Aplikacija je sliku čuvala onakvu
kakva stigne, pa su ti podaci stajali u bazi i u rezervnim kopijama.

## Šta se radi

`ImageMetadata` pre čuvanja ponovo sastavlja fajl od delova sa spiska; ono što nije na spisku otpada. Pikseli
se ne diraju, pa ne treba biblioteka za slike.

| Format | Ostaje | Otpada (primeri) |
|---|---|---|
| JPEG | okvir, tabele i skenovi, JFIF bez umanjene slike, ICC profil, Adobe zaglavlje do 12. bajta | EXIF, XMP, IPTC, komentari, MPF, rezervisani i nepoznati markeri, sve posle kraja slike |
| PNG | delovi za prikaz, boje, providnost i animaciju | `tEXt`, `iTXt`, `zTXt`, `tIME`, `eXIf`, nepoznati delovi |
| WebP | slika, providnost, animacija, ICC profil | EXIF, XMP, nepoznati delovi (i unutar kadra animacije), bajtovi preko dužine zaglavlja `VP8X` i `ANIM` |

**Orijentacija ostaje.** Telefoni ne okreću piksele nego upišu kako sliku treba prikazati; ta jedna vrednost
se upisuje u nov, inače prazan blok. Fajl čija se građa ne može pratiti se odbija sa porukom.

## Provera

- Testovi nad fajlovima sastavljenim deo po deo, sa prepoznatljivom rečju u svakom delu koji mora da nestane,
  i 24.000 nasumično oštećenih ulaza koji ne smeju da izazovu grešku servera.
- U pregledaču: slike napravljene u pregledaču sa ubačenim podacima, otpremljene i pročitane nazad. Sve se
  prikazuju, u istoj orijentaciji kao ulaz, bez ubačenog teksta.

## Šta nije urađeno

- Slike sačuvane pre ove izmene nisu prepravljene. Aplikacija nije bila objavljena; u razvojnoj bazi se nova
  slika otpremi ponovo.
- Prava fotografija sa telefona nije probana.
