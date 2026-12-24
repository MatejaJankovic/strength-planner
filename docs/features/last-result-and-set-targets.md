# Prošli put i cilj po seriji

Izveštaj o testiranju, ekran treninga: „Na karticu dodati red ‚Prošli put: 77,5 kg × 10, 9, 8, 8‘. Bez
toga dupla progresija nema oslonac: vežbač ne zna koji broj treba da nadmaši.“ Vlasnik je od novih
funkcija izabrao i **cilj po seriji** („danas 10, 9, 9, 8“).

## Šta piše na kartici

- **Prošli put: 80 kg × 10, 9, 8, 8.** Pokazuju se serije iste vežbe iz poslednjeg završenog treninga koji
  nije bio u deload nedelji. Prvo se gleda isti dan u istom bloku, a inače poslednje dizanje. Kad su serije bile na različitim težinama, svaka se piše sa svojom: „80 kg × 10,
  82.5 kg × 8“.
- **Danas po seriji: 10, 9, 9, 8.** Ovo se pokazuje samo dok je težina u polju ista kao prošli put.
  Ponavljanja na drugoj težini se ne porede serija po serija. Takođe se ne pokazuje uz kalibraciju, jer je
  tamo prva serija do otkaza. Ne pokazuje se ni u deload nedelji, ni u bloku održavanja, gde se zadržava
  ono što je izgrađeno.
- **„Ponavljanja · cilj“** tada pokazuje cilj serije koja se upisuje ili menja, a ne vrh opsega.
- **Na završenom treningu red se ne pokazuje.** „Prošli put“ bi tamo mogao da bude neki kasniji trening.

## Pravilo (`Domain/Algorithms/SetRepTargets.cs`)

Pri istoj težini traži se **jedno ponavljanje više nego prošli put**, u najslabijoj seriji, a od jednako
slabih u najranijoj. Tako 10, 9, 8, 8 (na ciljnoj rezervi) postaje 10, 9, 9, 8, baš kao u izveštaju.

- **Serija se čita na današnjoj ciljnoj rezervi**, a ne po golim ponavljanjima. Broji se koliko ponavljanja
  je serija vredela, uz rezervu koja je stvarno ostala, minus cilj. Tako 7 sa 3 u rezervi, kad je cilj 2,
  vredi 8. Serija do otkaza vredi svoja ponavljanja minus cilj. Isto čitanje koristi i progresija
  (`WorkingSet.EffectiveRir`).

- **Jedno ponavljanje po treningu, a ne po seriji.** Četiri serije sa po jednim više znače 10% više rada na
  istoj težini. To lifter na kraju opsega retko ima, a cilj koji se svake nedelje promaši prestaje da se
  čita.
- **Najslabija serija je mesto gde je ponavljanje najdostupnije**, jer je najdalje ispod ostalih. Od
  jednako slabih ide u raniju, jer je odmornija.
- **Nijedna serija ne traži manje od dna opsega.** Cilj ispod dna, kad se tačno ispuni, spušta težinu.
  Kad dno već podiže seriju iznad onoga što je pokazala, to je današnji korak, pa se ponavljanje ne dodaje
  (6, 6, 6 traži 8, 8, 8, a ne 9, 8, 8).
- **Nijedna serija ne traži više od cilja ponavljanja kartice na toj težini.** To je vrh opsega, ili više
  kod lakog tega (`StepAbsorption.RepsToEarnStep`). Iznad toga sledeće što se
  zarađuje je težina, ne ponavljanja. Kad su sve serije na cilju, cilj je cilj, a težinu diže progresija
  (`ProgressionEngine`).
- **Broj serija se prilagođava.** Ako danas ima više serija, dodatne ponavljaju poslednju. Ako ima manje,
  višak otpada.

## Šta je „prošli put“ (`LastPerformanceResolver`)

To su serije iz poslednjeg **završenog** treninga, osim onog koji se čita, u kome vežba ima serije.
„Poslednji“ se meri po tome kad su serije dignute, a ne po datumu iz plana, jer se trening može odraditi i
drugog dana.
- Trening u toku se ne računa.
- Ne računa se ni deload nedelja: progresija nastavlja od poslednje trenažne nedelje.
- Isti dan ima prednost, jer je iz njega izračunata današnja težina, ali samo u istom bloku. Imena dana se
  ponavljaju kroz šablone („Day A“ je u tri), a „Day A“ iz bloka od pre osam meseci nije trening iz koga
  je izračunata današnja težina. Van bloka važi poslednje dizanje.

## Šta je pregled našao

Pregled je našao sedam stvari u pravilu i oko njega. Sve su potvrđene i ispravljene.

| Nalaz | Šta se dešavalo | Revert pada |
| --- | --- | --- |
| Nema dna | Posle 7, 7, 7 sa 3 u rezervi (na cilju po efektivnom RIR-u) kartica je tražila „8, 7, 7“, a oznaka je pisala „cilj 7“ pod opsegom 8–12. Tačno to, uz RIR 2, spušta 100 kg na 97,5. Kod bočnog podizanja ista kartica je postavljala cilj i upozoravala kad se ispuni. | 1 |
| Gola ponavljanja | Serija do otkaza je dobijala ponavljanje više na istoj težini | 3 |
| Deload kao „prošli put“ | Nedelja posle deload-a čitala je namerno lakše serije | 1 |
| Bilo koji dan | Današnja težina je iz istog dana, a „prošli put“ je mogao biti drugi dan | 1 |
| Deload i održavanje | U deload nedelji i u održavanju cilj je tražio ponavljanje više | 2 |
| Plafon bez testa | Zamena plafona vrhom opsega ostavljala je sve testove zelenim | 1 |
| Vodič | „Ponavljanja · cilj N“ je u vodiču i dalje bio samo broj koji diže težinu | — |

Još jedna provera, samo novog pravila, našla je dve stvari. Obe su ispravljene, i svaka ima test koji pada
kad se ispravka vrati.
- Isti dan je imao prednost i iz starog bloka: „Day A“ od pre osam meseci pobeđivao je dizanje od prošle
  nedelje (revert pada 1).
- Ponavljanje se dodavalo i iznad dna (6, 6, 6 je davalo 9, 8, 8; revert pada 2).

Sitno: oznaka cilja za seriju koja se menja računala se po broju serije, a posle brisanja brojevi imaju rupu.
Sada se računa po položaju, a serija preko propisanih zadržava poslednji cilj.

## Brojevi

- Server 2326 → 2357, klijent 787 → 794 (posle spajanja sa #181).
- **Domen:** 19 testova.
  - Slučaj iz izveštaja.
  - Jedno ponavljanje po treningu.
  - Serija na cilju nije ta koja raste.
  - Sve serije na cilju i ponavljanja iznad cilja.
  - Laka težina sa višim ciljem.
  - Više i manje serija danas.
  - Svojstvo preko 2.000 slučajeva: uvek u opsegu, nikad ispod prošlog puta, tačno jedno ponavljanje
    više dok ima gde.
  - Dno opsega, serija do otkaza i rezerva iznad cilja.
- **Servis** (SQLite): 12 testova. Pored onih ispod: isti dan pre drugog, ali ne iz starog bloka, deload se ne računa, bez cilja
  u deload-u i održavanju, laka težina iznad vrha opsega, i serije teže od plana.
  - Slučaj iz izveštaja.
  - Poslednji po vremenu dizanja, a ne po planu.
  - Različite težine bez cilja.
  - Trening u toku se ne računa.
  - Vežba koja nije rađena.
  - Završen trening.
- **Klijent:** 7 testova kartice.
- **Revert merenja prve verzije** (pre pregleda; za ispravke iz pregleda vidi tabelu gore):

  | Vraćeno | Pada |
  | --- | --- |
  | +1 u svakoj seriji | 9 |
  | Računa se i trening u toku | 1 |
  | Najstariji umesto poslednjeg | 1 |

- **Uživo**, test nalog, 375 px: Bench Press u Day A je ranije odrađen jednom serijom 2.5 kg × 8, sa 2 u
  rezervi. Kartica pokazuje „Prošli put: 2.5 kg × 8“ i „Danas po seriji: 10, 9, 9, 9, 9, 9“. Današnji
  cilj rezerve je 1, pa ta serija vredi 9. Šest serija danas su sve kao ona, a ponavljanje više je u prvoj.
  Pre ispravki iz pregleda (gola ponavljanja) ista kartica je pisala „9, 8, 8, 8, 8, 8“.

## Usput

`loadLabel` je pisao 81,25 kg kao „81.3“ (`toFixed(1)`), i to se videlo i u listi upisanih serija. Ispravljeno je u
[Brojevi i datumi na srpskom](serbian-number-formats.md) (#194).
