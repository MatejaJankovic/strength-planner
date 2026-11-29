# .NET 10 i nginx 1.30

## Zašto

Pre objavljivanja aplikacija prelazi na aktuelno izdanje sa dugoročnom podrškom, .NET 10
(podržan do novembra 2028), a web slika na stabilnu liniju nginx-a 1.30.

## Šta je promenjeno

- `net10.0` u svim projektima, SDK u `global.json`, lokalni alat `dotnet-ef` 10.
- EF Core, Identity i JWT paketi 10, Npgsql 10, Swashbuckle 10, `System.IdentityModel.Tokens.Jwt`
  8.
- Slike `dotnet/sdk:10.0`, `dotnet/aspnet:10.0` i `nginx-unprivileged:1.30-alpine`.
- Swagger postavka za nov model biblioteke OpenAPI; `KnownIPNetworks` umesto zastarelog
  `KnownNetworks` za proxy mreže; testovi filtera vlasništva čitaju filtere novim pozivom.
- Iz test projekta i infrastrukture uklonjene su izričite reference na pakete koje okvir sada sam
  donosi ili koje više ne treba podizati zbog ranjivosti.

Pravila aplikacije se ne menjaju, a nema ni nove migracije.

## Provera

- Svi testovi prolaze na .NET 10, nema izmena modela koje bi tražile migraciju, a nijedan paket
  nema objavljenu ranjivost.
- Na privremenoj Docker postavci podaci su napravljeni prethodnom verzijom, pa su na istim
  volumenima pokrenute nove slike: stara prijava i stari token za obnavljanje i dalje važe,
  izvoz podataka se razlikuje samo u spisku prijava, a trening se završava i ispravlja.
- Ograničenje broja zahteva i dalje broji pravu adresu iza nginx-a, i kada zahtev sam navede
  drugu. Swagger u razvoju prikazuje prijavu tokenom. Provera web slike i compose postavke prolazi.
- U pregledaču na 375 px: prijava, trening sa upisom serije, plan, profil i analitika, bez
  grešaka u konzoli.
