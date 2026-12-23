# Kopiraj i izmeni ugrađeni šablon, i redosled vežbi u editoru

Izveštaj o testiranju: ko hoće „Upper/Lower, samo bez jedne vežbe“ morao je ceo šablon da otkuca iz početka, a
pogrešno dodata vežba se premeštala samo brisanjem svega iza nje.

## Šta je novo

- **„Kreni od ugrađenog šablona“** na ekranu Šabloni: izabereš šablon i cilj, pa „Kopiraj i izmeni“. Otvara se editor sa
  vežbama, serijama i ponavljanjima, a naslov dobija fokus. Šablon se upisuje tek na „Sačuvaj“, pa „Odustani“ ne
  ostavlja kopiju.
- **Strelice gore/dole** pored vežbe u editoru. Vežba se pomera sa svojim brojevima, fokus ide za njom, a čitač ekrana
  čuje novo mesto („Barbell Row: 2. od 3“).

## Zašto se bira cilj

Lični šablon nosi svoje brojeve, a ugrađeni ih izvodi iz cilja: čučanj je 3-6 u bloku snage i 8-12 u hipertrofiji, a blok
snage drugačije bira i ređa vežbe. Kopija bez cilja bi u bloku snage bila blok hipertrofije pod drugim imenom.

## Zašto kopiju pravi server

`GET /api/templates/{ključ}/copy?goal=` čita šablon istim putem kao generator (`WorkoutTemplateResolver`), a opseg i serije
iz istih funkcija. Klijent bi inače nosio drugu kopiju pravila o nivou, cilju i tipu vežbe.

Test poredi ono što vežbač dobije, a ne samu kopiju: za svaki ugrađeni šablon, nivo i cilj se napravi ceo blok od
originala i od sačuvane kopije, sa balansiranjem, i svaki red mora da bude isti. Isti su.

## Šta se ne prenosi

Raspored dana u nedelji. Samo ga Full Body (4 dana) ima svoj (prvi, treći, četvrti, šesti dan), da čučanj i rumunsko
mrtvo dizanje ne padnu u uzastopne dane. Kopija dobija uobičajen raspored za četiri dana. Lični šablon nema gde da ga pamti, a datumi su
predlog, pa zbog toga nije dodavana kolona; uputstvo to kaže.

Upozorenje šablona. Četiri ugrađena ga nose (na primer Full Body za dva dana: većina mišića ostaje ispod minimuma), a
lični šablon nema polje za njega. Zato se vidi pri izboru, pre kopiranja.

## Šta je našao pregled

- Redovi u editoru su praćeni po mestu, a ne po vežbi. Broj otkucan neposredno pre dodira strelice je ostajao na ekranu
  uz susednu vežbu, dok je u šablonu bio na pravoj: ekran je lagao, čuvanje ne. Sada se red seli zajedno sa poljima. Isto je važilo za dane kad se ukloni raniji dan.
- Odlazak sa ekrana dok kopija stiže je bacao grešku u konzoli. Zahtev se sada prekida.
- Zahtev za kopiju bez cilja je tiho davao brojeve za snagu, jer je snaga nula u nabrajanju. Sada je odbijen (400).

## Testovi

Server: `TemplateCopyTests` (11). Klijent: kopija (5) i redosled (5).
