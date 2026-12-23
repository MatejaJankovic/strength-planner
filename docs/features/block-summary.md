# Rezime bloka

Izveštaj o testiranju: posle 16 od 16 treninga na ekranu Trening ostaje spisak završenih nedelja, bez sledećeg koraka.

## Šta je sada

- Kad nijedan trening aktivnog bloka više ne čeka, ekran **Trening** pokazuje rezime: „15 od 16 treninga, 1 preskočen ·
  180 serija · 75.050 kg“, promenu procene maksimuma po vežbi i rekorde. Prikazuje se po pet redova, uz „Prikaži
  sve“. Napomena o vežbama bez maksimuma se tada ne prikazuje.
- Ispod je **„Napravi sledeći plan“**: otvara čarobnjak na strani Plan i vodi fokus na njega. Kad su svi blokovi
  odrađeni, ne pita se za gašenje starog plana, jer se ništa ne prekida.
- Ako plan ima još blokova, a sledeći nije napravljen (generisanje pri završetku sme da ne uspe), stoji „Otvori sledeći
  blok“. Strana Plan ga pravi čim se otvori.
- Isti rezime stoji u pregledu svakog završenog bloka na strani **Plan**. Kad se blok završi usred plana, sledeći odmah
  postaje aktivan, pa se rezime prethodnog čita tamo.

Server: `GET /api/analytics/block-summary?mesocycleId=` (`BlockSummaryReader`, `BlockProgress`).

## Odluke

- **Prva i poslednja trenažna nedelja, a ne prva i najbolja.** Najbolja od više procena je iznad prve i kad se ništa
  nije promenilo, pa bi svaki blok izgledao kao napredak. Najbolja se vidi kao rekord, što je druga tvrdnja.
- **Spisak ide od najvećeg rasta ka padu, a iznad njega piše kod koliko je vežbi procena veća**, da prvih pet ne deluje
  kao ceo blok.
- **Procene se čitaju iz serija, istim pravilom kao pri završetku treninga** (`E1RmCalculator.BestEstimate`). Stariji
  treninzi nemaju vezu sa svojim zapisom procene. Deload se izostavlja iz poređenja, a u tonažu ulazi.
- **Rekord obara ono što je važilo pre bloka**, i maksimum koji je vežbač sam upisao dok je blok trajao. Prva procena
  vežbe nije rekord, kao ni u rezimeu treninga.
- Računaju se samo završeni treninzi.

## Testovi

Server 2412 → 2421: `BlockProgressTests` (3), `BlockSummaryTests` (6). Klijent 856 → 872: `block-summary.spec.ts` (6),
`decimal.spec.ts` (1), ekran Trening (4), strana Plan (5).

Vraćeno pravilo obara svoj test: deload van poređenja, samo završeni treninzi, poslednja a ne najbolja nedelja, ručno
upisan maksimum, procene iz samog bloka, sledeći blok, tuđi blok; na klijentu izbor sledećeg koraka, pitanje za gašenje
plana, fokus na čarobnjak, rezime samo za završen blok i kasni odgovor za drugi blok.

Uživo, 390 px, na lokalnom test nalogu sa jednim blokom odrađenim kroz API (15 treninga, 1 preskočen, 180 serija): rezime
na oba mesta, „Prikaži sve“, prelaz u čarobnjak, bez prelivanja.
