# Izmena ličnog šablona

## Problem

„Izmeni“ pa „Sačuvaj šablon“ uvek je vraćalo „Greška na serveru. Pokušaj ponovo.“, a šablon je
ostajao kakav je bio. Pravljenje i brisanje su radili. Greška je našla put do ovde od uvođenja
ličnih šablona: izmenu nije zvao nijedan test, a nađena je tek kada su nove Docker slike
proverene kroz sve pozive API-ja.

Uzrok: pri izmeni se stari dani brišu, a novi dodaju u šablon koji EF već prati. Novi dani i
vežbe u njima nose ključ koji im je servis dodelio, pa ih je EF, nađene samo preko veze, uzimao
za postojeće redove. Slao je `UPDATE` za redove kojih nema i dobijao
`DbUpdateConcurrencyException`. Pri pravljenju se isto ne dešava, jer se ceo šablon dodaje kao
nov.

## Rešenje

Posle popunjavanja dana, `CustomTemplateService.UpdateAsync` ih izričito dodaje
(`UserWorkoutTemplateDays.AddRange`), čime i dani i njihove vežbe postaju novi redovi.

Već napravljen blok plana se izmenom ne menja: vežbe su prepisane u plan. Blok koji tek čeka
svoj red generiše se iz izmenjenog šablona.

## Provera

- `CustomTemplateServiceTests`: izmena istim sadržajem, zamena i preraspodela dana i vežbi bez
  zaostalih redova, dve izmene zaredom sa smanjivanjem, odbijena izmena i tuđ šablon. Na starom
  kodu padaju 3 od 5.
- U aplikaciji, na razvojnoj bazi: napravljen šablon, pa promenjeni ime i broj serija i dodati
  vežba i dan; `PUT` vraća 200, a izmena stoji i posle ponovnog učitavanja. Plan napravljen iz
  izmenjenog šablona nosi te vežbe i serije.
