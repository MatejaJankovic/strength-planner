# Rezime bloka

Izveštaj o testiranju: posle 16 od 16 treninga na ekranu Trening ostaje spisak završenih nedelja, bez sledećeg koraka.

## Šta je sada

- Kad nijedan trening aktivnog bloka više ne čeka, ekran **Trening** pokazuje rezime: „15 od 16 treninga, 1 preskočen ·
  180 serija · 75.050 kg“, promenu snage po vežbi, sa dve serije iz kojih je izračunata, i rekorde. Prikazuje se po pet redova, uz „Prikaži
  sve“. Napomena o vežbama bez maksimuma se tada ne prikazuje.
- Ispod je **„Napravi sledeći plan“**: otvara čarobnjak na strani Plan i vodi fokus na njega. Kad su svi blokovi
  odrađeni, ne pita se za gašenje starog plana, jer se ništa ne prekida.
- Ako plan ima još blokova, a sledeći nije napravljen (generisanje pri završetku sme da ne uspe), stoji „Otvori sledeći
  blok“. Strana Plan ga pravi čim se otvori.
- Isti rezime stoji u pregledu svakog završenog bloka tekućeg plana na strani **Plan**. Kad se blok završi usred plana, sledeći odmah
  postaje aktivan, pa se rezime prethodnog čita tamo.

Server: `GET /api/analytics/block-summary?mesocycleId=` (`BlockSummaryReader`, `BlockProgress`).

## Odluke

- **Porede se samo uporedive serije**, istim pravilom kao u oceni umora i granicama volumena (`StrengthChange`): sličan
  broj ponavljanja, ili ista težina kod izolacija preko 12. `StrengthChange.Pairs` sada vraća i sam par, pa ekran
  pokazuje šta je poređeno.
- **Dve najudaljenije nedelje koje par imaju, a ne prva i najbolja.** Najbolja od više procena je češće nego ne iznad prve
  i kad se ništa nije promenilo. Vežbe bez para se broje, da spisak ne deluje kao ceo blok.
- **Spisak ide od najvećeg rasta ka padu, a iznad njega piše kod koliko je vežbi snaga veća.**
- **Rekord obara ono što je važilo do te serije**: maksimum od pre bloka, i onaj upisan rukom ili iz test-serije pre nje.
  Sopstvene procene bloka nisu „ranije“. Prva procena vežbe nije rekord. Ovde se to razlikuje od oznake PR u
  rezimeu treninga: ona se dobija i kad vežba obori svoju prvu procenu iz istog bloka.
- Deload je izuzet iz poređenja i rekorda, a u tonažu ulazi.
- Računaju se samo završeni treninzi.

## Šta je pregled našao

- **Prva verzija je poredila najbolje procene dve nedelje**, pa je 107,5 kg x 12 i kasnije 110 kg x 8 u ravnom bloku
  čitala kao pad od 7,2%, crvenim slovima. Runda 11 je baš taj slučaj izmerila i zato postoji `StrengthChange`.
  Novi ekran ga nije pozvao.
- Test-serija u toku bloka nije ulazila u rekorde, pa je rezime mogao da proglasi rekord koji rezime treninga nije.
- Maksimum upisan posle rekordne serije ju je poništavao, a onaj upisan pre nje je pisao kao „pre bloka“.
- Rekord koji se razlikuje tek na drugoj decimali pisao je isti broj dvaput.
- Na strani Plan je rezime bio prigušen (75%), pa je sitan tekst padao ispod kontrasta 4,5.
- Uputstvo je na dva starija mesta opisivalo prethodno ponašanje, a tvrdilo je i da rezime ostaje posle novog plana.

**Ostaje:** kad se napravi nov plan, rezime starog više nema gde da se otvori, jer aplikacija ne prikazuje ugašene planove.

## Testovi

Server 2412 → 2430: `BlockProgressTests` (5), `BlockSummaryTests` (13). Klijent 856 → 874: `block-summary.spec.ts` (8),
`decimal.spec.ts` (1), ekran Trening (4), strana Plan (5).

Vraćeno pravilo obara svoj test: uporedive serije, najudaljenije nedelje, deload van poređenja, serije sa i bez telesne
mase, samo završeni treninzi, maksimum i test-serija do rekordne serije, procene iz samog bloka, stariji blokovi, sledeći
blok, tuđi blok; na klijentu izbor sledećeg koraka, pitanje za gašenje plana, fokus na čarobnjak, rezime samo za završen
blok i kasni odgovor za drugi blok.

Uživo, 390 px, na lokalnom test nalogu sa jednim blokom odrađenim kroz API (15 treninga, 1 preskočen, 180 serija).
