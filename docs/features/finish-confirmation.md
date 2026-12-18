# Pitanje pre završetka treninga

Izveštaj o testiranju, ekran treninga: „Završi trening“ je zatvarao trening bez reči i kad cele vežbe nisu
odrađene. Završen trening se posle vraća samo ispravkom, a sledeći trening tog dana već računa težinu iz
onoga što je upisano.

## Šta je sada

- Kad u treningu postoje upisane serije, a neka vežba nema nijednu, „Završi trening“ prvo pita, na mestu
  dugmeta: **„Nisi uradio Barbell Curl i Face Pull. Završi ipak?“**.
- Dugmad su „Završi ipak“ i „Nastavi trening“. „Nastavi trening“ samo zatvara pitanje i ne šalje ništa.
- Imena se nabrajaju kako se kaže: „A“, „A i B“, „A, B i C“ (`finish-check.ts`).
- **Trening bez ijedne serije ovde ne spada.** Za njega ekran već kaže da će se zabeležiti kao preskočen
  (G3, #177).
- **Vežba sa manje serija od predloga se ne pominje.** Pitanje je samo za cele vežbe, kao u izveštaju.

## Šta je pregled našao

Sve tri stvari su potvrđene i ispravljene. Svaka ima test koji pada kad se ispravka vrati (po 1).

- **Pitanje se vraćalo samo.** Kad poslednja neodrađena vežba dobije seriju, pitanje se sakrije, ali je
  „pitano“ ostajalo zapamćeno. Sledeća vežba bez serija (dodavanje vežbe, brisanje jedine serije) vraćala
  je pitanje bez novog dodira na „Završi trening“. Sada se pitanje zaboravlja čim neodrađenih vežbi više
  nema.
- **Fokus je padao na stranu.** Pritisnuto dugme nestaje, a čitač ekrana nije rekao ništa. Sada fokus ide
  na pitanje, a posle „Nastavi trening“ nazad na „Završi trening“.
- **„Završi ipak“ nije radilo ništa dok serija čeka slanje ili je odbijena**, a objašnjenje sa dugmeta
  („Čeka slanje serija: N“, „Reši neprihvaćene serije“) bilo je sakriveno. Prirodan odgovor na pitanje je
  da se odradi vežba koja nedostaje, a sa slabom vezom u teretani ta serija čeka. Dugme u pitanju sada
  ima ista stanja kao glavno dugme.

## Provera

- **Testovi:** 3 za pomoćnu funkciju i 5 za ekran (3 iz pregleda).
  Klijent 794 → 802 (posle spajanja sa #182), server bez izmena (2357).
  - Prvi test ekrana ide kroz dugmad: pitanje, „Nastavi trening“ bez zahteva, pa „Završi ipak“ šalje
    završetak.
  - Drugi: bez neodrađenih vežbi trening se završava odmah.
- **Revert merenje.** Bez pitanja pada test ekrana. Prvo merenje je palo na 33 testa: nepromenjeni test
  ostavlja otvoren zahtev za završetak, `afterEach` na tome pada, pa se testni modul ne resetuje i obara
  ostatak fajla. Uzrok je jedan pali test, a ostalo je posledica.
- **Uživo na 375 px**, na test nalogu:
  - Day A je započet i na prvoj vežbi je upisana jedna serija.
  - „Završi trening“ je pitao: „Nisi uradio Bench Press, Lateral Raise, Seated Leg Curl, Straight-Arm
    Pulldown i Cable Fly. Završi ipak?“
  - „Nastavi trening“ je vratio dugme.
  - Serija je zatim obrisana, a početak otkazan, pa je nalog ostao kakav je bio.
