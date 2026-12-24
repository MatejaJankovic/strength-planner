# Naslovi strana, kontrast i logo

Tri sitnice iz izveštaja o testiranju koje se vide na svakom ekranu.

## Naslov strane

Svi ekrani su se u istoriji pregledača i među karticama zvali „Strength Planner“. Sada je naslov „Istorija · Strength
Planner“, „Plan · Strength Planner“ i tako dalje, i čitač ekrana pri prelasku ima šta da kaže. Naslovi stoje uz rute u
`app.routes.ts`, a ime aplikacije dodaje `core/routing/page-title.ts`. Test traži da svaki ekran ima svoj naslov, pa nova
ruta bez njega ne prolazi.

## Kontrast u svetloj temi

Greške, upozorenja i „Sačuvano“ su bili ispisani istim jarkim bojama kojima se boje trake i ivice, a tekst u tim bojama
na beloj pozadini nije dovoljno čitljiv. Paleta je već imala tamnije nijanse za tekst (`--color-danger-ink`,
`--color-above-ink`, `--color-optimal-ink`, `--color-accent-ink`), samo ih ta mesta nisu koristila.

| Tekst | Pre | Posle |
|---|---|---|
| greška na kartici | 3,68 | 8,40 |
| greška u obojenom okviru, na stranici | 2,93 | 6,69 |
| „Sačuvano“ na kartici | 3,32 | 6,29 |
| izmenjen broj serija u rezimeu | 1,79 | 8,36 |
| dugme „Obriši nalog“ | 3,68 | 8,40 |
| prigušen tekst na čipu | 4,24 | 4,77 |

Prag je 4,5 (WCAG AA za običan tekst). Prigušena siva je jedina boja palete koja je promenjena, za nijansu tamnija.

Završen blok na ekranu „Plan“, broj preskočenih treninga u njemu i nedelja bez treninga u trendu su bili prigušeni
providnošću, pa je izbledeo i tekst (do 2,4). Sada se završen blok razlikuje pozadinom, a prazna nedelja bojom teksta;
broj preskočenih piše kao ostatak reda. Skripta ne dozvoljava providnost van ugašenih kontrola. To je našao tek pregled: merenje na ekranu nije računalo providnost.

U podešavanjima svako prazno polje za promenu lozinke sada kaže šta fali, i polje se više ne razvlači kad se pored njega pojavi
poruka.

`scripts/check-theme-contrast.py` je do sada obarao CI samo zbog tamne teme, jer je svetla imala slabe parove iz ranijih
rundi, a neka mesta iz tabele nije ni merio. Sada pada i kad u svetloj temi neki tekst ode ispod praga. Ispod 3,0 u svetloj temi ostaju onemogućeno dugme, koje WCAG
izuzima, i oznake MEV i MAV na traci volumena, čiji brojevi pišu i u tekstu ispod trake.

## Logo

Znak u zaglavlju je 44 px, a učitavala se slika od 512 px i 196 kB, na svakoj strani. Novi fajl `icons/logo-132.png` ima
9 kB i dovoljan je za ekran gustine 3.

Logo, ikone i `favicon.ico` nemaju heš u imenu, a nginx ih je slao sa rokom od godinu dana, pa izmenjena ikona ne bi stigla
do onih koji su je već otvorili. Sada se šalju sa `no-cache`: pregledač pita da li je fajl isti i dobije kratak odgovor.
Ko je ikone sačuvao ranije, drži ih do isteka starog roka, ali znak u zaglavlju ima novo ime, pa ga to ne pogađa.

„Planiraj. Kidaj. Napreduj.“ je sada i opis stranice, koji pregledači i pretraživači prikazuju uz naslov.
