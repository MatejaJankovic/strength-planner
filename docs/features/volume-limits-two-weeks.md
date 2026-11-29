# Dve neobračunate nedelje u granicama volumena

## Problem

Granice volumena uče iz svake odrađene nedelje koja još nije obračunata. Kada su dve takve
nedelje čekale isti završetak, a mišić još nije imao lični red granica, obe su ga dodavale.
Jedinstveni indeks (korisnik, mišićna grupa) odbijao je upis, ceo završetak treninga se
poništavao, a trening je ostajao „u toku“. Svaki sledeći pokušaj padao je isto. Isto bi se
desilo i pri čuvanju ispravke završenog treninga.

Do dve neobračunate nedelje dolazi retko (zaključeno iz koda): kada se poslednja dva treninga
nedelje završe istovremeno, pa je nijedan zahtev ne vidi kao gotovu, ili za nedelje odrađene pre
nego što je učenje granica uvedeno.

## Rešenje

`VolumeLandmarkService` uz redove iz baze uzima i one koje je ranija nedelja istog obračuna tek
dodala, pa kasnija nedelja nastavlja od njih umesto da doda drugi.

## Provera

- `SessionCompletionTests`: neobračunata nedelja pa završetak sledeće, i ista dva obračuna kroz
  ispravku; obe nedelje se broje, jedna za drugom. Treći test drži da se nedelja ocenjuje prema
  granicama pod kojima je odrađena, pri završetku i pri ispravci.
- Na PostgreSQL-u, na privremenoj Docker postavci: sa starom slikom API-ja završetak vraća 500
  (`23505`, `IX_UserVolumeLandmarks_UserId_MuscleGroupId`) i na ekranu piše „Greška na
  serveru“; sa ispravkom se isti trening završava, a obe nedelje su obračunate. Stanje
  neobračunate nedelje namešteno je upitom u toj privremenoj bazi.

## Šta je pregled našao

Prva verzija je upisivala granice posle svake nedelje. Ocena umora, koja dolazi odmah zatim,
tada je čitala MRV koji je ista nedelja upravo spustila, pa je jedna naporna nedelja računata
dvaput: 19 serija sa četiri otkaza ocenjeno je 0,605 umesto 0,568 i pretvaralo narednu nedelju
u deload. To bi pogodilo svaki završetak nedelje blizu MRV-a, ne samo retki slučaj sa dve
nedelje. Upis je uklonjen.

## Ograničenja

Dva istovremena zahteva koji obračunavaju različite nedelje i dalje se mogu sudariti: ako mišić
još nema lični red, jedan zahtev ne uspe, a ponovljen prolazi; ako ga ima, pomeraj jedne nedelje
može da se izgubi.
