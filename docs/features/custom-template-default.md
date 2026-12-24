# Lični šablon: blok prvo prati ono što si upisao

## Šta je bilo

- Čarobnjak je i uz lični šablon predlagao „Prilagodi ciljnom volumenu". Ko je upisao 3 serije, dobijao je 5, a izbor koji to
  objašnjava stajao je ispod, neizabran.
- Editor šablona je govorio da upisani brojevi „važe za prvu nedelju". To je tačno samo u ravnom rasporedu. U linearnom i
  obrnutom osnova je **treća** nedelja, a prva ima seriju manje.

## Šta je sada

- Uz lični šablon čarobnjak predlaže **„Prati moj šablon"**, a „Prilagodi ciljnom volumenu" ostaje drugi izbor. Uz ugrađeni
  šablon izbora nema: on nosi raspored vežbi, a ne nameru o volumenu (`SetAllocationRule`).
- **Održavanje je izuzetak**: i uz lični šablon predlaže se ciljni volumen. Blok održavanja se na minimalni volumen (MEV) spušta samo
  balansiranjem, pa bi praćenje šablona pravljenog za rast zadržalo sve serije. Izmereno na kopiji Upper/Lower šablona, srednji
  nivo: 96 serija nedeljno umesto 66. Kad se promeni cilj bloka, predlog se menja sa njim, osim ako je vežbač već sam izabrao.
- Ono što si u bloku sam izabrao pamti se na tom bloku: ostaje kad promeniš cilj, i vraća se kad sa ugrađenog šablona pređeš na
  lični. Dok nisi birao, važi predlog. Dodat blok nasleđuje izbor prethodnog, kao i njegov šablon i raspored.
- Editor kaže u kojoj nedelji stoje upisani brojevi, a isto piše i u uputstvu.
- Planovi koji već postoje zadržavaju svoj izbor.

Pravilo je na serveru (`SetAllocationRule.SuggestedFor`), odakle čarobnjak dobija predlog blokova. Klijent ga primenjuje i sam
kad se šablon promeni u već otvorenom čarobnjaku.

## Cena

Praćenje šablona ne ispravlja serije ni ka cilju ni ispod granice oporavka (MRV), i to piše uz izbor. Ko upiše svoje brojeve,
to i traži. Ali kopija ugrađenog šablona nosi brojeve koje je dao sistem, pa se tu vidi šta balansiranje inače radi. Izmereno nad
svim ugrađenim šablonima, kao da su kopirani bez izmene, u hipertrofiji (parovi nedelja i mišić, u 45 periodizovanih nedelja):

| Raspored | Nivo | Iznad MRV-a, prati / prilagođava | Ispod MEV-a, prati / prilagođava |
|---|---|---|---|
| Linearan | početnik | 22 / 0 | 79 / 22 |
| Linearan | srednji | 30 / 0 | 50 / 16 |
| Linearan | napredni | 8 / 0 | 94 / 32 |
| Obrnut | početnik | 39 / 0 | 99 / 25 |
| Obrnut | srednji | 33 / 0 | 73 / 17 |
| Obrnut | napredni | 13 / 0 | 118 / 34 |

U ravnom rasporedu iznad MRV-a nema nijednog. Zato za kopiju ugrađenog šablona u linearnom ili obrnutom rasporedu vredi izabrati
„Prilagodi ciljnom volumenu".
