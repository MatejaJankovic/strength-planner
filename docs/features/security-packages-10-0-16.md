# Paketi na 10.0.16 i Dependabot za bezbednosna ažuriranja

## Šta je urađeno

- Svi `Microsoft.*` paketi i lokalni alat `dotnet-ef` su podignuti sa 10.0.15 na 10.0.16 (API, Infrastructure, testovi,
  `.config/dotnet-tools.json`).
- `Microsoft.Bcl.Cryptography` je dobio **direktnu** referencu 10.0.16 u `StrengthPlanner.Infrastructure.csproj`.
  Aplikacija ga ne koristi sama; povlači ga `Microsoft.IdentityModel.Tokens` 8.23.0 i traži 10.0.2. Direktna referenca
  podiže verziju za svaki projekat koji zavisi od Infrastructure (API i testovi). Kada `Microsoft.IdentityModel.Tokens`
  sam zatraži zakrpljenu verziju, referenca može da ode; komentar u `.csproj` to kaže.
- `npm audit fix`: `css-what` 8.0.0 → 8.1.0. To je razvojna zavisnost (koristi je alat za build), ne ide korisniku.
- `.github/dependabot.yml`: NuGet, npm i GitHub Actions, sa `open-pull-requests-limit: 0`. Tako nema redovnih PR-ova
  za svaku novu verziju, a bezbednosna ažuriranja i dalje otvaraju PR čim se pojavi advisory. Bezbednosna ažuriranja se
  uključuju u podešavanjima repozitorijuma (Settings → Advanced Security → Dependabot security updates); fajl samo
  kaže gde da se gleda. Ovo je drugi pokušaj: u #38 je Dependabot bio uključen i za redovne nadogradnje, otvorio
  sedamnaest PR-ova za jedan dan i bio isključen. Granica 0 gasi baš taj deo. `docs/security.md` je usklađen.

## Zašto

CI korak `dotnet list package --vulnerable` je od 15. 12. crven. Advisory-ji koje je prijavljivao:

| Paket | Verzija | Ozbiljnost | Advisory |
| --- | --- | --- | --- |
| Microsoft.Extensions.Identity.Core | 10.0.15 | visoka | GHSA-fq9x-gv3c-8fxr |
| Microsoft.Bcl.Cryptography (posredno) | 10.0.2 | visoka | GHSA-jhxf-6qff-p2jg |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore, Microsoft.Extensions.Identity.Core | 10.0.15 | umerena | GHSA-47j5-f64q-w7xc |

Dependabot postoji zato što CI prijavljuje nalaz tek pri sledećem pokretanju, i samo onome ko ga pročita.

## Paket nije ceo posao: runtime

Ova tri advisory-ja ne pogađaju samo NuGet pakete, nego i deljeni .NET runtime (`Microsoft.AspNetCore.App`,
`Microsoft.NETCore.App`) do 10.0.15. To menja šta `.csproj` može da popravi:

- **Testovi** učitavaju `Microsoft.Extensions.Identity.Core` kao paket, pa ih bump popravlja.
- **API i Infrastructure** imaju `FrameworkReference` na `Microsoft.AspNetCore.App`, pa SDK taj paket izbacuje iz
  grafa (`packagesToPrune` u `obj/project.assets.json`). U `bin/` API-ja nema `Microsoft.Extensions.Identity.Core.dll`:
  API ga učitava iz runtime-a koji je instaliran na mašini ili u slici. Za njega ispravka stiže tek sa runtime-om
  10.0.16 ili novijim.
- `Microsoft.AspNetCore.Identity.EntityFrameworkCore` i `Microsoft.Bcl.Cryptography` nisu izbačeni iz grafa, pa njih
  bump zaista menja (oba DLL-a su u `bin/` API-ja).

Posledica: **ispravka je potpuna tek kad se slika API-ja ponovo napravi sa `--pull`** (uputstvo, korak 15), jer
`aspnet:10.0` je plutajuća oznaka i bez `--pull` Docker uzima sliku koja je već na serveru. Posle toga proveriti
verziju u kontejneru: `docker compose exec api dotnet --list-runtimes` treba da pokaže `Microsoft.AspNetCore.App 10.0.16`
ili noviji. `dotnet list package --vulnerable` (i CI korak i Dependabot) runtime ne vidi, pa čist ispis o tome ne kaže
ništa.

Lokalno je instaliran runtime 10.0.11 (SDK 10.0.303), pa razvojni API i dalje radi na starom runtime-u dok se SDK ne
nadogradi. To je izbor razvojne mašine i ne ide u repozitorijum.

## Docker slike i Dependabot

Dependabot bezbednosna ažuriranja ne pokrivaju Docker slike (baza advisory-ja nema Docker ekosistem), pa Docker nije u
`dependabot.yml`. Slike API-ja i weba imaju plutajuće oznake (`sdk:10.0`, `aspnet:10.0`, `node:24-alpine`,
`nginx-unprivileged:1.30-alpine`) koje osvežava `--pull`. `restic` u slici za kopije je namerno fiksiran na 0.20.0 i
`--pull` ga ne pomera: diže se ručno.

## Provera

- `dotnet list package --vulnerable --include-transitive`: pre izmene 3 projekta sa ranjivim paketima, posle izmene nijedan.
  To meri pakete, ne runtime (vidi gore).
- `npm audit`: pre izmene 1 umerena (css-what), posle 0.
- `dotnet build`, `dotnet test` (2272 od 2272), `npm run build` i klijentski testovi (690 od 690) prolaze.
- Ponašanje aplikacije se ne menja, pa provera kroz pregledač ovde ne bi ništa dokazala. Ono što izmena menja meri se
  komandama iznad.
