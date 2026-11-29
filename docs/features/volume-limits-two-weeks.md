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

`VolumeLandmarkService.AdaptPendingWeeksAsync` upisuje posle svake nedelje, pa sledeća čita
granice koje je prethodna ostavila i nastavlja od njih. Oba pozivaoca (završetak treninga i
ispravka) već drže transakciju, pa se i dalje upisuje sve ili ništa.

## Provera

- `SessionCompletionTests`: neobračunata nedelja pa završetak sledeće, i ista dva obračuna kroz
  ispravku; obe nedelje se broje, jedna za drugom.
- Na PostgreSQL-u, na privremenoj Docker postavci: sa starom slikom API-ja završetak vraća 500
  (`23505`, `IX_UserVolumeLandmarks_UserId_MuscleGroupId`) i na ekranu piše „Greška na
  serveru“; sa ispravkom isti trening se iz aplikacije završava, a obe nedelje su obračunate.
  Stanje neobračunate nedelje namešteno je upitom u toj privremenoj bazi.

## Ograničenja

Dva istovremena zahteva koji prvi put pomeraju isti mišić iz različitih nedelja i dalje mogu da
se sudare na istom indeksu. Tada jedan zahtev ne uspe, a ponovljen prolazi.
