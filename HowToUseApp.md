# Kako se koristi Strength Planner

Uputstvo za novog korisnika, korak po korak — od registracije do prvog završenog bloka.
Pisano je na srpskom jer je i ceo interfejs aplikacije na srpskom, pa se nazivi dugmadi
poklapaju sa onim što vidiš na ekranu.

Aplikacija je **lični trener za snagu**: ti unosiš šta si odradio, a sistem računa šta
treba da uradiš sledeći put. Ne pamti tuđe podatke i nema deljenje — jedan nalog, jedan
vežbač.

---

## Sadržaj

1. [Pre nego što počneš](#1-pre-nego-što-počneš)
2. [Korak 1 — Registracija](#korak-1--registracija)
3. [Korak 2 — Poznati maksimumi (1RM)](#korak-2--poznati-maksimumi-1rm)
4. [Korak 3 — Prvi plan](#korak-3--prvi-plan)
5. [Korak 4 — Ekran „Trening"](#korak-4--ekran-trening)
6. [Korak 5 — Logovanje treninga](#korak-5--logovanje-treninga)
7. [Korak 6 — Rezime posle treninga](#korak-6--rezime-posle-treninga)
8. [Korak 7 — Statistika](#korak-7--statistika)
9. [Korak 8 — Profil, podešavanja i vežbe](#korak-8--profil-podešavanja-i-vežbe)
10. [Nedeljni ritam](#nedeljni-ritam-kako-ovo-izgleda-u-praksi)
11. [Pravila koja sistem primenjuje](#pravila-koja-sistem-primenjuje)
12. [Česta pitanja i problemi](#česta-pitanja-i-problemi)
13. [Šta aplikacija ne radi](#šta-aplikacija-ne-radi)

---

## 1. Pre nego što počneš

Aplikacija se otvara u pregledaču. Najlakše pokretanje celog sistema (baza + API + web):

```bash
docker compose up --build
```

Zatim otvori `http://localhost:8080`.

Za razvojni režim (bez Docker-a) potrebni su lokalni PostgreSQL, .NET SDK 10 i Node ≥ 22:

```bash
dotnet run --project src/StrengthPlanner.API
```

```bash
npm --prefix strength-planner-web start
```

Detalji su u [`README.md`](README.md). Interfejs je pravljen za telefon — radi i na
desktopu, ali je najprijatniji na uskom ekranu, jer se u teretani koristi telefonom.

Donja navigacija ima tri stavke, i sve ostalo se otvara iz njih:

| Stavka | Šta je tamo |
|---|---|
| **Trening** | aktivni blok, spisak nedelja i treninga, ulaz u upis serija |
| **Plan** | dugoročni plan — lanac blokova; **ovde se plan pravi i briše** |
| **Profil** | pregled podataka, pa dalje na statistiku, istoriju, vežbe i šablone; olovka za izmenu, zupčanik za nalog |

---

## Korak 1 — Registracija

Otvori `/register` (ili „Registruj se" sa ekrana za prijavu). Registracija je čarobnjak:
**jedno pitanje po ekranu**, sa trakom napretka na vrhu i strelicom nazad ako želiš da
ispraviš prethodni odgovor. Osam koraka:

| # | Pitanje | Ograničenje | Na šta utiče |
|---|---|---|---|
| 1 | **Ime** | obavezno, do 64 karaktera | naslov tvog profila |
| 2 | **Email i lozinka** | email do 256 karaktera; lozinka **bar 10**, najviše 128 | prijava |
| 3 | **Pol** | opciono — ima i „Ne želim da navedem" | evidencija |
| 4 | **Telesna masa (kg)** | 30–300 | opterećenje vežbi sa sopstvenom masom (zgib, sklek); drži je ažurnom |
| 5 | **Visina (cm)** | 100–250, opciono — ima i „Ne želim da navedem" | evidencija |
| 6 | **Uzrast** | nalog od navršenih 16 godina | evidencija |
| 7 | **Nivo iskustva** i pristanak na obradu podataka | Početnik / Srednji nivo / Napredni | **bitno** — menja ceo program |
| 8 | **Poznati maksimumi (1RM)** | vidi sledeći korak | početna opterećenja |

Masa, visina i uzrast unose se klizačem sa velikim brojem, a ispod njega stoji i polje za
precizan unos ako ti je lakše da otkucaš. **Vrednost je unapred popunjena** — pomeri klizač
ako nije tačna, jer se ono što ostaviš upisuje u profil.

Nalog nastaje tek posle sedmog koraka, kada pritisneš **„Napravi nalog"**. Ako odustaneš na
petom ekranu, ništa nije napravljeno.

**Pristanak.** Na sedmom koraku stoji polje kojim pristaješ da aplikacija obrađuje podatke o tvom
telu i treningu, među kojima su odgovor o tome kako se osećaš i beleške. Bez njega dugme za nalog
ostaje ugašeno. Link **„Pročitaj politiku privatnosti"** otvara se u novoj kartici, pa uneti odgovori
ostaju. Ista stranica je dostupna sa ekrana za prijavu i iz Podešavanja. Aplikacija ne zamenjuje
trenera ni lekara.

**Potvrda adrese.** Ako server šalje poštu, posle „Napravi nalog" stiže poruka sa linkom (važi
najviše 24 sata). Otvori ga, upiši lozinku i dodirni **„Potvrdi adresu"**: prijavljuje te i vodi na
unos maksimuma. Dok adresa nije potvrđena, prijava ne radi; poruka na ekranu je ista kao za pogrešnu
lozinku, a ispod nje stoji **„Pošalji link ponovo"** (najviše jedna poruka u 2 minuta i tri na sat). Na isto
dugme vodi i istekao link: prijavi se, pa ga zatraži. Nalog koji se ne potvrdi briše se 7 dana posle
registracije. Ako registruješ adresu koja već ima nalog, ekran izgleda
isto, a poruka ti kaže da nalog postoji. Na serveru bez pošte nalog radi odmah, kao do sada.

Jedno polje zaista menja plan, pa ga popuni iskreno.

**Nivo iskustva** povlači više stvari odjednom:

| | Početnik | Srednji nivo | Napredni |
|---|---|---|---|
| Vežbi po treningu | 5 | 6 | 6 |
| Najviše složenih vežbi po treningu | 3 | 2 | 2 |
| Serija po vežbi na startu | 3 | 4 | 4 |
| Granice volumena (MEV/MAV/MRV) | ×0,8 | ×1,0 | ×1,2 |
| Automatski deload zbog umora | **ne** | da (prag 0,60) | da (prag 0,50) |
| Planirani deload u ravnom bloku | **ne** (četvrta nedelja je trenažna) | da | da |

Početnik namerno **ne** dobija rani deload. Priručnik za deload kaže „Početnici ne treba da
razmišljaju o ovome", a kod netreniranih ni deload sa smanjenim volumenom nije ni pomogao ni
odmogao rastu mišića (Pancar i sar. 2026). Zato ni ravan blok od četiri nedelje nema planirani
deload, jer bi to bila četvrtina treninga. Periodizovan blok ga zadržava: i priručnikova
linearna i obrnuta šema završavaju nedeljom deload-a, a najteže nedelje bloka vode baš ka
njoj. Plan sastavljen samo od ravnih blokova početniku zato nema nijednu nedelju
rasterećenja; ako je želiš, izaberi linearan model.

Napredni vežbač kreće sa istim brojem serija kao srednji nivo, iako priručnik za njega kaže
„manji volumen". Taj manji volumen podrazumeva napredne tehnike (drop set, rest-pause), a njih
aplikacija ne modeluje. Bez njih bi manje serija značilo manje stimulusa baš za vežbača čije
granice stoje najviše.

Dve složene vežbe po treningu su takođe odstupanje: priručnik naprednom daje „do 3 složene vežbe nedeljno, pretežno
izolacije". Sa jednom po treningu dan za gornji deo tela ima ili potisak ili povlačenje, pa Upper/Lower nije imao nijedno
veslanje.

U bloku hipertrofije **Upper/Lower (4 dana)** i **Upper/Lower x3** naprednom daju MEV za svaki mišić u svakoj nedelji, kao i
Upper/Lower + Push/Pull/Legs, Push/Pull/Legs sa šest dana i Legs Specialization. Ostali ne:

- **Full Body (3 i 4 dana):** listovi i trbuh nemaju nijednu vežbu, jer uz dve složene ostaju četiri mesta za izolacije;
- **Push/Pull/Legs (3 dana):** grudi se treniraju jednom nedeljno, a jedan trening nosi najviše oko 11 serija jednog mišića,
  pa staju na 11 naspram 12. Trbuh ima 5 naspram 7, a u lakšim nedeljama periodizovanog bloka latovima i bicepsu fali po
  jedna serija;
- **Full Body (2 dana):** isto bez listova i trbuha, a ispod su i leđa, bočni deltoid i biceps.

U bloku snage izolacija ima najviše 4 serije, pa je ispod više njih:

- **Upper/Lower (4 dana):** bočni deltoid i listovi (8 naspram 10) i biceps (7 do 9 naspram 10); na **Upper/Lower x3** samo
  bočni deltoid. To je svesna cena kraćih treninga: peta nedelja linearnog bloka snage na Upper/Lower (4 dana) ima 96 serija
  umesto 120;
- **Full Body (3 dana):** gornja leđa 3,5 do 5 naspram 6, jer nijedna od dve složene vežbe nije veslanje, i zadnja loža 5,5
  do 6,5 naspram 7. U lakšim nedeljama periodizovanog bloka (prva linearnog, prve dve obrnutog) malo ispod su i grudi,
  bočni deltoid i biceps. Listovi i trbuh nemaju vežbu, kao ni na ostalim Full Body šablonima;
- **Full Body (2 dana)** i **Push/Pull/Legs (3 dana)** su ispod za većinu mišića: leđa, biceps, kvadriceps, gluteuse, listove i
  trbuh. Za snagu uzmi šablon sa više treninga;
- **Upper/Lower + Push/Pull/Legs:** listovi (8); **Legs Specialization:** bočni deltoid (8).

Upper/Lower, sa četiri dana ili x3, je najbolji izbor za naprednog.

Koliko puta nedeljno treniraš se ovde ne unosi. To je prvo pitanje kad praviš plan, jer od njega
zavisi šablon: šablon od tri dana *jeste* „tri treninga nedeljno".

> **Zaboravljena lozinka** se postavlja ponovo samo na serveru koji šalje poštu (vidi „Česta
> pitanja"). Bez pošte izgubljena lozinka znači izgubljen nalog. U oba slučaja je čuvaj u menadžeru
> lozinki.

Posle „Napravi nalog" (ili posle potvrde adrese preko linka) aplikacija te vodi na osmi korak — unos maksimuma. Ako osvežiš
stranicu na tom koraku, ostaješ na njemu; ne vraća te na početak.

---

## Korak 2 — Poznati maksimumi (1RM)

Ekran **„Poznati maksimumi"** traži procenu maksimuma za jedno ponavljanje. Iz tog broja
se računaju **početna radna opterećenja u prvoj nedelji** prvog bloka.

Ponuđeno je pet osnovnih vežbi: Back Squat, Bench Press, Deadlift, Overhead Press,
Barbell Row.

**Kako se unosi:**

1. Za svaku vežbu podesi vrednost — dugmad `−` i `+` menjaju po 2,5 kg, ili ukucaj broj
   direktno (0–500 kg).
2. Klikni **Sačuvaj** za tu vežbu. Brojač na vrhu prati koliko je sačuvano („Sačuvano 2 / 5").
3. Ako vežbaš još nešto što ti je bitno, izaberi je u **„Dodaj vežbu iz kataloga"** i
   dodaj joj 1RM na isti način.
4. **Nastavi na plan**. Kad si došao sa ekrana „Trening" ili sa tek napravljenog plana, dugme je **Nastavi na trening**.

**Vežbe koje diže sopstvena masa** (zgib, sklek, iskorak) se ovde ne unose. Njihov maksimum
je *ukupno* opterećenje — telo plus ono što je dodato — pa uneto „100" ne bi značilo ništa
određeno. Sistem ga procenjuje sam, iz prvih serija koje odradiš ili iz test-serije (vidi
niže). Takvu vežbu možeš dodati na spisak iz kataloga, ali njen red nema polje za broj: piše
„Samo iz serije" i, kad procena postoji, njenu vrednost — inače „Još nema procene". U brojač
„Sačuvano" se ne računa.

**Ako ne znaš svoj 1RM**, imaš tri opcije, sve tri legitimne:

- **Prijavi test-seriju.** Dugme *„Izračunaj iz test-serije"* u redu vežbe otvara tri polja:
  težina, ponavljanja i RIR. Uneseš seriju koju si stvarno odradio, a sistem iz nje računa
  maksimum — istom formulom kojom to radi i za serije iz treninga. Primer: 100 kg × 5 uz
  RIR 1 daje 120 kg.
- Preskoči vežbu. Trening će za nju pisati *„Nema poznatog maksimuma za ovu vežbu - unesi
  težinu po osećaju"*, ti prvi put uneseš šta si stvarno radio, i od tog trenutka sistem računa
  dalje sam.
- Unesi konzervativno. Prenizak start se popravi za nedelju-dve, previsok znači promašene
  serije od prvog dana.

**Ograničenje test-serije:** najviše **12 ponavljanja** i najviše **RIR 3**. Dalje od otkaza
Epley procena ne važi — ista serija prijavljena sa rezervom od pet „čita" oko 12% više nego
do otkaza, i takva naduvana vrednost bi ostala startna vrednost narednog bloka. Zato se
takav unos odbija, a ne prihvata uz napomenu.

**Vežbe koje diže sopstvena masa** (zgib, sklek) nemaju polje za broj: ne bi se znalo da li
je uneto sa telom ili bez njega. Ali **test-serija radi i za njih** — uneseš samo ono što si
dodao (0 ako ništa), a telesnu masu sistem pridoda sam iz profila. To je jedini način da
zgib dobije startno opterećenje pre prvog treninga.

**Brisanje.** Dugme *„Obriši"* uklanja zapis iza prikazane vrednosti. Pošto ekran prikazuje
baš onu vrednost od koje plan polazi, brisanje je način da pogrešno unet broj prestane da
bude ta vrednost. Ako iza njega stoji stariji zapis, on dolazi na njegovo mesto.

> **Kasnija izmena:** ovaj ekran nema stavku u navigaciji. Ako hoćeš da ga ponovo otvoriš
> (npr. posle pauze, da resetuješ startna opterećenja), idi na adresu `/onboarding`, ili klikni
> dugme u napomeni na ekranu „Trening" kad nekoj vežbi bloka maksimum fali ili je star, ili
> **„Unesi maksimume"** na tek napravljenom planu, kad nekoj vežbi fali.
> Novi unos ne briše stari, ali **ono što ručno upišeš poništava starije procene** — tako se
> naduvana procena može ispraviti naniže. Test-serija to **ne** radi: ona je i sama procena,
> iste vrste kao one iz odrađenih treninga, pa se sa njima nadmeće po istom pravilu (najbolja
> u prozoru od 56 dana). Ekran prikazuje upravo vrednost od koje plan polazi.

---

## Korak 3 — Prvi plan

Trening nastaje **samo kroz dugoročni plan** (makrociklus). Zvuči kao mnogo za početak, ali
nije: plan sme da ima **samo jedan blok**, i to je tačno ono što drugde zovu „jedan
mezociklus". Kad kasnije poželiš više, dodaješ blokove istom čarobnjaku.

Zato je **A** plan od jednog bloka, **B** plan od više njih, a **C** je za one koji hoće da
sami sastave šablon pre toga.

### A) Plan od jednog bloka (preporučeno za početak)

Kartica **„Plan"** → **„Napravi plan"** (ako plan već imaš, dugme je **„Novi plan"**).

Prvo pitanje je **koliko dana nedeljno treniraš**. Prema odgovoru se predlaže šablon: 2 dana Full Body (2 dana),
3 dana Full Body, 4 dana Upper/Lower, 5 dana Upper/Lower + Push/Pull/Legs, 6 dana Push/Pull/Legs x2. Ako već imaš plan,
pitanje je unapred odgovoreno šablonom iz njegovog poslednjeg bloka, i taj šablon ima prednost za svoj broj dana. Isto važi
kad kreneš od svog šablona. Predlog važi za sve blokove, a u svakom možeš da
izabereš drugi.

> Posle odgovora stoje **dva** predložena bloka (hipertrofija pa snaga), jer se ciljevi
> smenjuju. Za plan od jednog bloka obriši drugi kantom pored njegovog naslova.

Zatim biraš:

**1. Šablon.** Devet ugrađenih, plus tvoji lični ako si ih napravio (vidi **C**). Svaki
šablon pokazuje dane i vežbe koje nosi.

| Šablon | Dana nedeljno |
|---|---|
| Full Body (2 dana) | 2 |
| Full Body | 3 |
| Push/Pull/Legs | 3 |
| Upper/Lower | 4 |
| Full Body (4 dana) | 4 |
| Upper/Lower + Push/Pull/Legs | 5 |
| Legs Specialization (5 dana) | 5 |
| Push/Pull/Legs x2 | 6 |
| Upper/Lower x3 (6 dana) | 6 |

Ako šablon nosi upozorenje (npr. dvodnevni: *„za većinu mišića ostaju ispod minimalnog
efektivnog volumena, pa je rast mali"*), ono se prikazuje odmah ispod naziva. Pročitaj ga pre
izbora.

Šablon je **ponuda, ne propis**: svaki dan u katalogu ima više vežbi nego što trening
zaista dobija, a koliko ih uđe i koje odlučuje tvoj nivo iskustva (složene vežbe uvek prve).

**2. Cilj.**

| Cilj | Opseg ponavljanja | Ciljni RIR |
|---|---|---|
| **Snaga** | 3–6 za glavna dizanja, 8–12 za ostale složene vežbe **i za izolacije** | 2 |
| **Hipertrofija** | 8–12 za sve vežbe | 1 |
| **Održavanje** | 6–10 za složene vežbe, 8–12 za izolacije | 3 |

> **Održavanje** je blok za period kad nemaš vremena ili energije i hoćeš samo da sačuvaš ono što
> si izgradio. Tri stvari ga razlikuju od ostalih ciljeva.
>
> - **Volumen oko MEV-a.** Nedeljni cilj svakog mišića je njegov MEV, najmanje što aplikacija
>   zna da brani. Literatura kaže da bi i manje držalo: trećina ili devetina doze održala je
>   mišićnu masu kod mladih (Bickel i sar. 2011), a jedan trening nedeljno sa jednom serijom po
>   vežbi snagu i veličinu mišića do 32 nedelje, ako se težina zadrži (Spiering i sar. 2021;
>   oba rada su čitana preko sažetaka, ne celog teksta).
>   Ispod MEV-a aplikacija ništa ne opisuje, pa cilj stoji na njemu. Šablon i dalje nosi
>   *sve* svoje vežbe, svaka sa najmanje dve serije, pa mišić sa mnogo vežbi završi iznad MEV-a;
>   za kraći trening napravi lični šablon sa manje vežbi i izaberi održavanje, a **Broj serija** ostavi na „Prilagodi
>   ciljnom volumenu": blok koji prati šablon se na MEV ne spušta.
> - **Težine se ne podižu.** Isti opseg znači istu težinu kao u hipertrofiji: 6 + 3 i 10 + 3 su,
>   po Epley-u, isto što i 8 + 1 i 12 + 1, pa je šipka ista, uz dva ponavljanja manje i dva više
>   u rezervi. Kad sve serije stignu do vrha opsega, težina **ostaje** (u ostalim blokovima tad
>   raste). Serija mnogo lakša od cilja i dalje daje težu težinu, jer to vraća napor na cilj, a
>   ne napreduje.
> - **Granice se iz ovog bloka ne uče.** Nedelja je namerno na MEV-u, pa o MAV-u i MRV-u ne kaže
>   ništa, a umor ili pad snage na tako malom volumenu je skoro sigurno život, ne trening. Umor
>   spustio bi MRV, a snaga koja se samo oporavlja posle teškog bloka spustila bi MEV i time i
>   sledeći cilj održavanja. Ocena umora radi, ali je u održavanju mnogo manje osetljiva (rezerva se meri prema cilju 3, pa deload stiže tek kad
>   je pola serija do otkaza a ostale su na RIR 0 (srednji nivo), odnosno oko dve rezerve ispod cilja (napredni)).
>
> Blok održavanja je uvek **ravan** (četiri nedelje, četvrta je deload, a početnik je trenira kao
> ostale), šta god da zatražiš, i nikad nema seriju do otkaza za procenu maksimuma, ni uz lični šablon
> sa sopstvenim opsegom. Plan sa više blokova održavanja ponavlja isti blok umesto da smenjuje ciljeve.

> Opseg prati vežbu, a ciljni RIR blok. Trojka na bočnom podizanju nije provera sile:
> snaga se izražava u pokretima koji mogu da nose opterećenje, pa izolacija i u bloku snage
> ostaje u opsegu u kome ima smisla. Isto važi i za složene vežbe koje nizak opseg ne podnose
> — iskorak, bugarski čučanj, step-up, rumunsko mrtvo na jednoj nozi, goblet čučanj i sklek:
> na jednoj nozi i sa nestabilnim osloncem trojka ruši tehniku, a sklek i goblet čučanj
> nemaju gde da prime teret. Lični šablon nosi opsege koje si sam uneo.
>
> Izolacija ide **8–12** u svakom bloku, i najviše **4 serije** u bloku snage, odnosno **5** u ostalim. Mišić raste slično
> u širokom opsegu ponavljanja kad je serija blizu otkaza (Schoenfeld i sar. 2017; 2021), pa više ponavljanja ne bi
> donelo više rasta, a rezervu je preko 12 ponavljanja verovatno teže proceniti. Cena je da laka bučica duže čeka korak
> (vidi „Korak mora da stane u ono što serija može"). Blok napravljen ranije zadržava svoj opseg i svoje serije.

**3. Raspored kroz nedelje (periodizacija).**

| Model | Trajanje | Kako izgleda |
|---|---|---|
| **Ravan** | 4 nedelje | isti propis svake nedelje; napredak nosi dupla progresija |
| **Linearan** | 6 nedelja | serije rastu (srednji nivo: 3 → 4 → 4 → 5 → 5), a ponavljanja i rezerva padaju: najteže su dve nedelje pred deload |
| **Obrnut** | 6 nedelja | teško dok si svež, volumen pred kraj |

> Čarobnjak predlaže linearan model za svaki blok. Priručnik obrnut model vezuje za snagu, ali
> literatura to ne podržava: u direktnom poređenju linearan je dao veću snagu od obrnutog
> (Prestes i sar. 2009), a pregled istraživanja zaključuje da obrnut nije efikasniji ni za
> snagu (González-Ravé i sar. 2022). Ni za rast mišića obrnut model nema prednost. Obrnut
> model i dalje možeš da izabereš. Promena cilja bloka ne menja model koji si izabrao, a novi
> blok dobija model prethodnog. Izuzetak je održavanje: ono je uvek ravno i ekran ne nudi izbor.
>
> Linearan blok počinje lakši po **rezervi**, ne po ponavljanjima: kod hipertrofije opseg 8–12
> već stoji na gornjoj granici od 12, preko koje procena maksimuma ne važi. Isto zato faza
> volumena obrnutog modela kod hipertrofije nosi **serije**, a ne ponavljanja; kod snage (3–6)
> se pomeraju i ponavljanja.
>
> Blok napravljen ranije može da nosi stariji linearan raspored — više serija na početku,
> manje pred kraj — i u planu piše „Linearan (stari)". On ostaje kakav je bio.

U svakom modelu je **poslednja nedelja deload** (rasterećenje), osim u ravnom bloku
početnika: tamo je i četvrta nedelja trenažna.

**4. Naziv i datum početka.** Naziv se predlaže iz šablona i prati ga dok ga ne otkucaš sam; datum je danas, ali ga možeš
pomeriti, najviše godinu dana unazad ili unapred. Datumi treninga se iz njega razmeštaju kroz nedelju, tako da slične složene vežbe
(čučanj i mrtvo dizanje, benč i potisak za ramena) ne padnu u uzastopne dane: Legs
Specialization smenjuje dane za noge i gornji deo, a Full Body (4 dana) ide prvog, trećeg,
četvrtog i šestog dana od početka (pon, sre, čet, sub kad počneš u ponedeljak). Tu jedan par
ipak ostaje — RDL pa leg press — jer četiri full-body treninga u sedam dana ne mogu bez njega.
Lični šablon zadržava redosled dana koji si mu dao. Sledeći blok plana kreće tamo gde se
završavaju nedelje prethodnog, da raspored važi i na prelazu. Datumi su predlog — trening sme
da se pomeri.

Klik na **„Napravi plan"** generiše ceo blok odjednom — sve nedelje, svi treninzi, sve
vežbe sa serijama, opsegom ponavljanja i ciljnim RIR-om. Posle toga piše koji je prvi trening, uz dugme
**„Počni prvi trening"**, a ako nekim vežbama fali maksimum, i dugme za unos.

Ako u bloku ima vežbi za koje nemaš unet maksimum, ekran „Trening" to **kaže** na vrhu:
koliko ih je, koje su prve po imenu, i dugme koje vodi na unos. Nije prepreka — plan radi i
bez njih, samo prvi put težinu uneseš po osećaju — ali više nije ni prećutano.

> Pravljenje novog plana **gasi prethodni aktivni** (ne briše ga — samo prestaje da bude
> aktivan). Zato „Napravi plan" prvo **pita**, i imenuje plan koji se gasi; potvrda je
> drugi klik. Kad je tekući plan ceo odrađen, ne pita, jer se ništa ne prekida. Odrađeni treninzi i procene maksimuma ostaju, ali se na taj plan više ne
> vraćaš kroz ekran „Trening". Brisanje je zasebno dugme, opisano niže.

### B) Više blokova u lancu

Isti čarobnjak, samo dodaš blokove: do **6**, dugmetom „Dodaj blok". Podrazumevano smenjuju
ciljeve (hipertrofija → snaga → …; blok održavanja ostaje održavanje), ali svakom bloku sam biraš
cilj, raspored i šablon.
Ispod se vidi ukupno trajanje plana.

Ključna stvar: **generiše se samo prvi blok**. Ostali čekaju svoj red i prave se tek kad
prethodni završiš — od 1RM vrednosti koje tada važe, a ne od današnjih. Zato blok koji je
na čekanju piše *„Generiše se kad prethodni blok bude gotov"*.

Na ekranu „Plan" se posle toga vidi vremenska linija blokova sa statusom (**U toku**,
**Na čekanju**, **Završen**) i trakom napretka `odrađeno / ukupno treninga`.

**Klik na blok ga otvara.** Šta ćeš videti zavisi od toga da li je već generisan:

| Stanje bloka | Šta se vidi |
|---|---|
| generisan | dani prve nedelje sa vežbama i `serije×ponavljanja` |
| završen | rezime bloka (vidi „Kad je blok gotov"), pa dani prve nedelje |
| na čekanju | dani i vežbe šablona, **bez brojeva** |

Blok na čekanju nema brojeve zato što još nisu izračunati — nastaju kad mu dođe red.

**Brisanje plana** je na istom ekranu, ispod vremenske linije. Traži potvrdu i **trajno
briše ceo plan**: sve blokove, sve treninge i sve odrađene serije u njima. Procene 1RM
preživljavaju (e1RM trend ostaje), ali tonaža i volumen tih blokova nestaju. Pojedinačan
blok se ne briše — plan je celina.

### C) Lični šablon — svoje vežbe, serije i ponavljanja

Ako ti nijedan ugrađeni šablon ne odgovara, napravi svoj: **„Profil"** → dugme
**„Šabloni"**, ili direktno `/templates`.

Biraš sve sam:

- **dane** — koliko ih ima i kako se zovu (1–7);
- **vežbe u svakom danu** (1–12), iz kataloga i iz svojih vežbi. Redosled je onaj kojim ih dodaš, a menjaš ga strelicama
  pored naziva vežbe;
- **broj serija** za svaku vežbu (2–10);
- **opseg ponavljanja** za svaku vežbu (od 3 do 12 za složenu vežbu, do 20 za izolaciju;
  donja granica ne sme biti veća od gornje). Nova vežba dobija opseg 8–12.
  Ako u oba polja upišeš **isti broj**, dobijaćeš tačno toliko ponavljanja — 5×5 je program,
  pa se i propisuje kao 5, ne kao 5–6. Periodizacija taj broj pomera kroz blok
  (5 → 8 u nedelji volumena, 3 u nedelji intenziteta), ali ga ne razvlači u opseg;
- **trajanje u sekundama** umesto ponavljanja, kad je vežba **na vreme** (plank): od 5 do 600 s, a nova kreće od
  30–60 s. Trajanje se kroz blok ne menja, menjaju se samo serije.

**Ne moraš da kreneš od praznog.** Na istom ekranu, pod **„Kreni od ugrađenog šablona"**, izaberi šablon i cilj, pa
**„Kopiraj i izmeni"**. U editoru se otvara ono što bi ti blok sa tim ciljem propisao na tvom sadašnjem nivou: iste vežbe,
isti redosled, serije i ponavljanja. Šablon nastaje tek kad klikneš „Sačuvaj šablon". Tri razlike u odnosu na original:

- brojevi ostaju takvi i kad kasnije promeniš nivo ili kopiju za snagu upotrebiš u bloku hipertrofije;
- kopija šablona Full Body (4 dana) dobija uobičajen raspored za četiri dana (prvi, drugi, četvrti i peti dan nedelje),
  a original prvi, treći, četvrti i šesti, da čučanj i rumunsko mrtvo dizanje ne padnu u uzastopne dane;
- upozorenje koje neki ugrađeni šabloni nose (na primer da većina mišića ostaje ispod minimuma) vidiš kad šablon izabereš
  za kopiranje, ali ga sačuvana kopija više ne pokazuje.

Možeš imati do 20 sačuvanih šablona. Dugme **„Napravi plan"** na šablonu otvara čarobnjak sa njim.

Granice za serije i ponavljanja nisu proizvoljne — iste su one koje periodizacija ionako
primenjuje. Da su šire, uneo bi broj koji bi ti plan tiho promenio. Gornja granica od 12
ponavljanja ima poseban razlog: preko nje Epley procena ne važi, pa serija ne bi dala
podatak za e1RM trend, rekorde ni ocenu umora.

Dva pravila koja aplikacija ne dozvoljava da prekršiš: ista vežba se ne sme pojaviti dvaput
u istom danu, i dva dana ne smeju nositi isti naziv.

**Razlika u odnosu na ugrađene šablone.** Ugrađeni šablon je *ponuda* — nosi više vežbi
nego što trening dobija, a nivo iskustva bira koliko ih uđe. **Lični šablon je propis**: u
trening ulazi tačno ono što si izabrao, onim redom kojim si izabrao. Ako upišeš dve vežbe u
dan, trening ima dve vežbe, i kad si napredan i kad si početnik.

**Šta i dalje radi sistem.** Tvoji brojevi su **osnova bloka**, a ne konačna reč. U ravnom rasporedu tako izgleda
svaka trenažna nedelja, a u linearnom i obrnutom **treća**; ostale se pomeraju od nje:

| Radi i dalje | Šta to znači za tvoje brojeve |
|---|---|
| Periodizacija | tvoj opseg i serije se pomeraju kroz nedelje kao i svaki drugi (linearan model: serija manje na startu, serija više i ponavljanja manje pred kraj). Izolaciju talas ne diže preko 4 serije u snazi i 5 u ostalim blokovima, ali broj koji si sam upisao ostaje i kad je veći |
| Deload | poslednja nedelja polovi **tvoj** broj serija, vraća **tvoj** opseg ponavljanja i diže ciljni RIR za dva (osim u ravnom bloku početnika, gde je i poslednja nedelja trenažna) |
| Ciljni volumen | samo uz izbor „Prilagodi ciljnom volumenu": predlog serija se pomera ka cilju **te nedelje** (vidi „Nedeljni volumen"), ali ostaje blizu tvog broja — osim glavnih dizanja u bloku snage (složenih vežbi kojima si dao opseg do 6), koja nedeljni cilj ne pomera s propisa te nedelje |
| Progresija iz serija | opterećenje raste iz onoga što stvarno odradiš, isto kao inače |

Primer (napredan nalog): uneseš Bench Press **6 serija × 5–8**, cilj hipertrofija, linearan
raspored.

| Nedelja | Šta piše u treningu |
|---|---|
| 1 | `5 × 5–8`, rezerva jedna više |
| 3 (osnova) | `6 × 5–8` — tačno ono što si uneo |
| 5 | `7 × 3–6` |
| 6 (deload) | `3 × 5–8` |

Deload polovi **tvojih šest** na tri; da si uzeo ugrađeni šablon, polovio bi četiri serije
koliko naprednom vežbaču sledi po nivou, i dobio bi dve. I vraća **tvoj** opseg `5–8`, a ne
`8–12` koji nosi cilj hipertrofije.

Lični šablon se bira i u dugoročnom planu (**B**), u padajućem meniju „Šablon treninga" za
svaki blok.

**Izmena i brisanje** idu sa istog ekrana, ali ne znače isto za planove koji već postoje i
za one koji tek treba da se naprave:

- **Već generisan mezociklus se ne menja.** Vežbe, serije i opsezi su prepisani u sam plan
  kad je napravljen, pa izmena šablona ne dira blok koji je u toku.
- **Blok dugoročnog plana koji čeka svoj red — menja se.** On se generiše tek kad mu dođe
  red, iz šablona kakav bude tada.
- **Brisanje takvog šablona aplikacija odbija** dok ga čeka blok tekućeg plana koji još nije
  generisan. Prvo obriši taj plan, ili sačekaj da blok bude napravljen. Raniji plan koji je
  novi plan zamenio šablon više ne zadržava.

---

## Korak 4 — Ekran „Trening"

Ovo je početni ekran i tu ćeš provoditi najviše vremena.

Na vrhu su naziv bloka i tri oznake: **Cilj**, **Početak**, **Trajanje**. Ispod je spisak
nedelja sa njihovim treninzima; završene nedelje su skupljene u jedan red.

Šta se čita sa ekrana:

- **„Nastavi trening"** — trening koji si započeo, gde god da je u bloku. Ako nijedan nije u toku,
  **„Sledeći trening"** je prvi planiran. To je ono što treba da uradiš.
- **Dan** — npr. „sre, 16. 12.". Uz planiran i preskočen trening stoji dan po planu, a uz završen dan kad si ga
  stvarno odradio, i kad „Završi" stisneš tek sutradan. Današnji je istaknut i ispred dana piše „danas". Plan se ne pomera ako kasniš: i dalje radiš
  onaj sa oznakom „Sledeći trening", bez obzira na datum.
- **Status svakog treninga** — `Planirano`, `U toku`, `Završeno`, `Preskočeno`.
- **Broj vežbi** u tom treningu.
- **Završena nedelja** stoji u jednom redu, npr. „Nedelja 1 · 4 od 4 treninga". Dodirni je da vidiš treninge. Kad se
  sa treninga vratiš na listu, ona stoji tamo gde si je ostavio.
- **„Unesi maksimume"** — pojavljuje se dok neka vežba bloka nema poznat maksimum. Na ekranu koji otvara te vežbe su
  prve na spisku.
- **Deload** oznaka na nedelji rasterećenja. Ako piše **„Deload zbog umora"**, tu nedelju
  je pomerio sistem na osnovu izmerenog zamora, a ne kalendar.
- **„Umor 0,42"** — ocena umora izračunata iz završene nedelje (0 = odmoran; rasterećenje
  povlači ocena od 0,60, a za napredne 0,50; najviše može da bude 1,20, kad su svih pet signala na
  maksimumu). Pojavljuje se tek kad je nedelja gotova.

Oznake koje nisu svakodnevne (**RIR**, **e1RM**, **TM**, **deload**) na treningu, u rezimeu i u statistici imaju
kratko objašnjenje uz ikonicu ⓘ: dodir ga otvara, a drugi dodir zatvara. Objašnjenje ocene umora stoji u završenoj
nedelji, kad je otvoriš.

Ovaj ekran **ništa ne pravi i ništa ne briše** — on je samo za trening. Blok koji je u toku
pripada planu, pa bi prekid usred njega ostavio plan bez bloka. I pravljenje novog plana i
brisanje zatečenog stoje na kartici **„Plan"**.

---

## Korak 5 — Logovanje treninga

Klik na trening otvara ekran sesije. Redosled je uvek isti:

### 1. Započni trening

Dugme **„Započni trening"**. Dok trening nije započet, polja za unos su zaključana — to je
namerno, da se plan ne bi „popunjavao" kod kuće.

Ako u bloku već traje drugi trening, aplikacija pita pre početka: „Nastavi započeti" otvara taj trening,
a „Započni i ovaj" ipak počinje ovaj. Trening započet greškom vraćaš na plan dugmetom **„Otkaži
početak"**, dok u njemu nema nijedne serije.

### 2. Za svaku vežbu

Svaka vežba je jedna kartica. Otvorena je samo **tekuća vežba**, a ostale su skupljene u jedan red: naziv,
upisane serije („80 kg × 10, 9, 9") ili, dok ih nema, propis („4 × 8–12 · 80 kg"), i broj serija („2/4").
Kad upišeš poslednju propisanu seriju, vežba se skupi i otvori se sledeća. Dodir na naziv otvara bilo koju
drugu vežbu, a dodir na naziv otvorene je skuplja. Vežba koju si sam otvorio ostaje otvorena i za seriju
preko predloga. Koja je vežba tekuća, ekran gleda po redu vežbi: polazi od poslednje vežbe na listi koja
ima bar jednu seriju. Ako joj fale serije, ona je tekuća; ako ne fale, tekuća je prva posle nje kojoj
fale. Zato vežba koju ostaviš sa serijom manje ne iskače dok radiš one posle nje. Tek kad posle
poslednje rađene nema vežbe kojoj fale serije, ekran se vraća na prvu raniju kojoj fale. Na završenom
i preskočenom treningu sve vežbe su skupljene, a vežba bez serija piše „nije odrađeno". Dok ispravljaš
završen trening, otvorena ostaje vežba koju si otvorio.

Beleška uz vežbu, zamena i uklanjanje su u meniju sa **tri tačke** (⋮) pored naziva. Kad je broj serija
promenjen u odnosu na propis (vidi „Pravila koja sistem primenjuje"), pored naziva stoji ikonica **ⓘ**,
koja otvara objašnjenje.

Na otvorenoj kartici piše šta se traži:

- **Opseg** — npr. `8–12` ponavljanja.
- **RIR cilj** — koliko ponavljanja treba da ostane u rezervi (npr. `1`).
- **Težina serije** — predlog sistema; dugmad `−` i `+` menjaju je za **korak te vežbe**
  (šipka 2,5 kg, bučice 2 kg, mašina 5 kg — podesivo na ekranu „Vežbe").

Iznad polja za ponavljanja piše **„Ponavljanja · cilj N"**: N je broj ka kome dupla
progresija radi. Kad ga sve serije dostignu, težina ide gore (detalji niže, u „Pravila koja
sistem primenjuje"). Obično je N vrh opsega. Kod lakih tegova može da bude i više: bočno
podizanje sa 8 kg na koraku bučica od 2 kg piše **cilj 17**, i ispod težine objašnjava
zašto — skok na 10 kg je 25%, a posle njega ne bi stiglo ni do dna opsega. Cilj se računa iz
težine koju upravo unosiš, pa se menja kad je promeniš. Uzak ili fiksan propis (5×5) se ne
produžava — tamo korak nosi rezerva — a u deload nedelji cilj je uvek vrh opsega.

Iznad težine stoji **„Prošli put: 80 kg × 10, 9, 8, 8"**: serije iste vežbe iz poslednjeg
završenog treninga, koji nije bio u deload nedelji. Prvo se gleda isti dan u istom bloku, a inače
poslednji put kad je vežba rađena. Uz njega stoji i **„Danas po seriji: 10, 9, 9, 8"**, ali samo dok je težina
ista kao prošli put. Cilj traži **jedno ponavljanje više nego prošli put**, u najslabijoj seriji.
Serija se pri tom čita na današnjoj rezervi: 7 ponavljanja sa 3 u rezervi, kad je cilj 2, vredi
kao 8. Nijedna serija ne traži manje od dna opsega ni više od cilja N. Kad dno opsega već traži
više nego što je prošli put pokazano, to je današnji korak i ponavljanje se ne dodaje. Dok cilj po seriji važi,
„Ponavljanja · cilj" pokazuje cilj baš te serije. Težina se i dalje diže tek kad sve serije stignu
do N. U deload nedelji i u bloku održavanja nema cilja po seriji, nego stoji samo „prošli put".

Predlog težine dolazi iz tri izvora, i aplikacija kaže iz kog:

| Šta piše | Odakle predlog |
|---|---|
| ništa posebno | iz onoga što si **stvarno digao** isti dan prethodne nedelje |
| *„Predlog je prenet sa poslednje težine…"* | sa poslednje težine te vežbe u bloku, jer je na prethodnom treningu tog dana **nisi radio** (trening je preskočen, ili je vežba bila zamenjena) |
| *„Predlog je izveden iz tvog maksimuma…"* | iz **poznatog 1RM-a**, jer za tu vežbu još nema odrađenog treninga od koga bi se računao |
| *„Nema poznatog maksimuma za ovu vežbu"* | **nema ga** — unesi težinu po osećaju, dalje sistem računa sam |

Predlog iz maksimuma se pojavljuje i kad tek uneseš maksimum za vežbu koja ga nije imala: plan je već
napravljen, ali predlog se računa pri otvaranju treninga, pa nov broj važi odmah.

**Kod bučica se unosi težina jedne bučice, ne zbir obe.** Tako je i korak podešen: stalak
se pomera po 2 kg po bučici (10, 12, 14…), pa bi uneti zbir davao predloge kojih na stalku
nema — 42 kg tamo gde postoje 40 i 44. Isto važi i za tonažu i za procenu maksimuma: svi
brojevi za vežbu sa bučicama govore o jednoj strani, dosledno.

**0 kg kod vežbe koja se opterećuje spolja** aplikacija označava kao grešku (kod šipke dodaje i
da i prazna šipka ima težinu — olimpijska oko 20 kg). Serija upisana na nuli ne daje ni procenu maksimuma ni tonažu, a iz nje se ne može
izvesti ni predlog za sledeći put. Vežbe koje nosi sopstvena masa su izuzete — tamo 0 znači
„sopstvenom masom", što je tačan unos, a vežba na vreme (plank) se obično i radi na nuli.

Kod vežbi koje diže sopstvena masa polje se zove **„Dodatno opterećenje"** i u njega ide
samo ono što si stavio na sebe (pojas, traka) — **0 znači sopstvenom masom**. Ispod polja
piše koliko je to kilograma za tebe: zgib nosi celu telesnu masu, sklek oko dve trećine,
iskorak oko 85%. Taj deo ulazi u sve računice: procenu maksimuma, korekciju opterećenja,
tonažu i rekorde. U spisku odrađenih serija se piše `TM × 10` ili `TM + 5 kg × 8`.

Za svaku odrađenu seriju:

1. Podesi **težinu** (ako se razlikuje od predloga).
2. Podesi **ponavljanja** (1–100).
3. Izaberi **RIR** (0–5) — koliko si ponavljanja mogao još da uradiš.
4. Ako je serija išla **do otkaza**, čekiraj **„Serija do otkaza"**. RIR se tada
   automatski tretira kao 0, a ispod se pojavi objašnjenje šta to znači za sledeći trening.
5. **Dodaj seriju**.

**Vežbe na vreme** (plank, ili tvoja vežba tog tipa) umesto ponavljanja traže **trajanje u sekundama** (1–600, dugmad
idu po 5). RIR-a, otkaza ni predloga težine nema: iz izdržaja se ne računa maksimum. Napreduješ kroz trajanje, a kad
sve serije stignu do gornje granice, dodaš opterećenje ili izabereš težu varijantu (u bloku održavanja i u deload-u taj
savet se ne prikazuje). Težina koju si koristio čeka te i sledeći put, i kad između preskočiš nedelju. Posle deload-a
te čeka težina koja je bila u planu, i kad si u njemu držao manje. U spisku piše `45 s`, a sa tegom `24 kg × 45 s`.

Serija se odmah pojavljuje u spisku ispod (`80 kg × 10 · RIR 1`). Sledeća serija nasleđuje
težinu, ponavljanja i RIR prethodne — otkaz se **ne** nasleđuje, jer je izuzetak, ne
pravilo.

Grešku ispravljaš ikonicama pored serije: **olovka** za izmenu, **kanta** za brisanje.

**Kad nema veze.** Serija se prvo zapiše na telefonu, pa šalje. Ako server nije dostupan, ostaje na ekranu sa
oznakom **„Čeka slanje"** i odlazi sama: čim se veza vrati, kad ponovo otvoriš aplikaciju ili na **„Pošalji sada"**.
Dok nisu poslate, možeš da ih menjaš i brišeš, a traka na vrhu ekrana kaže koliko ih je. Ponovljeno slanje ne pravi
duplu seriju. Izmena i brisanje **već poslate** serije i dalje traže vezu.

Trening se **ne završava** dok neka njegova serija čeka: nove težine server računa iz serija koje ima. Ako server
neku seriju odbije (na primer, trening se više ne može ispraviti ili je vežba u međuvremenu zamenjena), stoji
označena sa razlogom i dugmadima **„Pokušaj ponovo"** i **„Odbaci"**; ista dugmad su i u traci na vrhu pod
**„Prikaži"**.

Ako je trening u međuvremenu **završen** (na drugom uređaju), a još može da se ispravi, serija koja stigne upisuje se
kao ispravka: nosi vreme poslednje serije tog treninga, a nove težine se računaju kad sačuvaš ispravku, ili same pre
nego što započneš ili preskočiš sledeći trening.

Aplikaciju **bez ikakve veze ne možeš da otvoriš**. Ako je zatvoriš ili je telefon ugasi, serije ostaju na
telefonu i šalju se kad je sledeći put otvoriš sa vezom.

> **Kalibraciona serija.** U poslednjoj trenažnoj nedelji bloka (pre deload-a) prva vežba
> svakog treninga nosi oznaku **„Kalibracija"**, za srednji i napredni nivo. Prvu seriju te
> vežbe odradi **do otkaza** na predloženoj težini, koliko god ponavljanja stigneš: polje
> tada piše „Ponavljanja · do otkaza", a kvačica „Serija do otkaza" je već uključena. Ostale
> serije idu po planu.
>
> Svaka druga procena maksimuma počiva na tvojoj proceni rezerve, a ona u proseku greši za
> oko jedno ponavljanje (Halperin i sar. 2022). Serija do otkaza nema rezervu koju treba
> proceniti, pa je njena procena najtačnija u bloku. Upisuje se kao i svaka druga procena:
> ako izađe viša od ostalih, sledeći blok kreće od nje, osim ako je više od 5% iznad sledeće
> najbolje (tada je pravilo iz „Start novog bloka" tretira kao preteranu i uzima sledeću); ako
> izađe niža, ne poništava ih, jer je poslednja trenažna nedelja ona u kojoj si najumorniji.
> Ni granice volumena ni ocena umora ovaj otkaz ne čitaju kao znak umora, jer ga je plan
> propisao, i ne porede ga sa serijama prethodne nedelje.
>
> Oznake nema za početnika (opterećenje mu ionako raste svake nedelje), ni gde serija ne bi
> mogla da se pročita: na propisanoj težini serija do otkaza staje oko vrha opsega plus ciljni
> RIR, a iznad 12 ponavljanja se procena ne uzima. Zato je nema u poslednjoj nedelji ravnog i
> obrnutog bloka hipertrofije (8–12 uz RIR 1); linearni blok, koji čarobnjak predlaže, i svaki
> blok snage je imaju.

> **Zamena vežbe.** Ako ti neka vežba ne odgovara (sprava je zauzeta, boli te zglob, nemaš
> šipku), **„Zameni vežbu"** u meniju sa tri tačke na kartici nudi vežbe koje blok može da propiše isto: isti
> glavni mišić, isti tip (složena ili izolaciona) i, za složenu, isti opseg (vežba na jednoj nozi
> ne zamenjuje čučanj u bloku snage). Latovi i gornja leđa su dva različita glavna mišića: zgib se
> menja pulldown-om, a veslanje veslanjem, ali ne jedno drugim. Biraš obim zamene:
>
> - **„Samo za ovaj trening"**, dok trening traje: menja se samo ovaj trening. Ostali treninzi bloka i
>   deload zadržavaju vežbu bloka, a kartica piše „Danas umesto: Bench Press". Ponuda zamena tada nudi i
>   vežbu bloka: njen izbor, „Vrati Bench Press", poništava zamenu i vraća joj težinu koju je imala. Kad
>   trening vratiš na plan („Otkaži početak") ili ga završiš bez ijedne serije, zamena se sama poništava.
>   Težina zamenske vežbe se ne prenosi na vežbu bloka. Sledeće nedelje vežba bloka ima težinu koju bi
>   imala posle preskočenog treninga, jer ovaj trening za nju ništa nije rekao. Uklanjanje vežbe sa takve
>   kartice uklanja mesto do kraja bloka, kao i inače. Vežba koja je danas zamenjena na jednom mestu ne
>   nudi se za zamenu na drugom. Današnja zamena ne može odmah da postane zamena do kraja bloka: prvo
>   „Vrati", pa „Do kraja bloka".
> - **„Do kraja bloka"**: vežba se menja u tom treningu i u svakom sledećem treningu istog dana.
>
> Opseg, rezerva i serije ostaju, a težina se računa iz maksimuma
> nove vežbe; ako maksimuma nema, unesi ga ili prvi put upiši težinu po osećaju. Vežba na vreme se menja
> samo drugom vežbom na vreme: trajanje i serije ostaju, a opterećenje biraš ponovo. Odrađeni,
> započeti i preskočeni treninzi ostaju sa vežbom koju su imali (preskočen trening je zadržava i
> kad ga vratiš na plan), a zamena nije moguća kad na vežbi već postoji upisana serija. Trening
> koji novu vežbu već ima zadržava staru, da je ne bi imao dvaput.
>
> **Dodavanje i uklanjanje vežbe.** Dugme **„Dodaj vežbu"** na dnu ekrana treninga nudi vežbe koje se
> rade sa opterećenjem ili na vreme, a još nisu u tom danu, sa mišićem koji direktno rade; **„Ukloni vežbu"** je u
> meniju sa tri tačke na kartici. Oba važe za taj dan **do kraja bloka**: u ovom treningu i u svakom sledećem treningu
> istog dana koji još čeka. Odrađeni i preskočeni treninzi, kao i ostali započeti, ostaju kakvi su bili (trening iz koga menjaš menja
> se i kad je u toku), a vežba na kojoj
> već postoji upisana serija ne uklanja se. Dodata vežba ide na kraj dana i dobija ono što bi joj blok
> propisao da je od početka bila u šablonu: opseg i rezervu prema tipu (složena ili izolaciona) i prema
> nedelji, broj serija prema tvom nivou, a težina se računa iz maksimuma, kao kod zamene. Vežba na vreme
> (plank) dobija 30–60 s i broj serija, bez predložene težine, osim ako si je u ovom bloku već radio istog
> dana: tada te čeka težina koju si poslednji put koristio. Kad blok cilja
> zonu volumena, serije ostalih vežbi se ponovo raspoređuju, pa dodata vežba i susedne mogu da dobiju
> više ili manje serija nego što propis kaže, kao i svaka druga. Dan sme da ima najviše 12 vežbi i mora da
> zadrži bar jednu. Uklonjena vežba se ne pamti: ako je kasnije dodaš, kreće od propisa bloka, a ne od
> onoga što si u njoj već radio (izuzetak je težina vežbe na vreme, kao što piše iznad).
>
> **Blok koji je već imao rasterećenje zbog umora ne prima nove vežbe.** Posle takvog rasterećenja
> nedelje više ne prate raspored bloka (planirana nedelja rasterećenja se oslobađa i preuzima fazu
> one koja je postala rasterećenje), pa propis po broju nedelje ne bi bio onaj koji nedelja nosi. Ekran
> to kaže kad pokušaš da dodaš vežbu; dodaj je u sledećem bloku. Uklanjanje je u takvom bloku moguće.
>
> Ugrađeni šabloni za zadnju ložu koriste **sedeći** pregib (Seated Leg Curl): u njemu je kuk
> savijen, pa mišić radi izdužen, i uz isti volumen dao je veći rast od ležećeg (Maeo i sar.
> 2021). Ako tvoj blok još ima Leg Curl, zamena vežbe ti nudi sedeći. Sledeći blok postojećeg
> plana dobija sedeći pregib **bez maksimuma**: ležeći se ne prenosi, jer se opterećenja dve
> sprave razlikuju, pa prvo opterećenje unesi ili upiši po osećaju. Incline Dumbbell Curl
> (pregib na kosoj klupi) je u katalogu za zamenu i za lične šablone; dokaz da je bolji od
> običnog pregiba je slabiji, pa ga šabloni ne nameću.

> **Kad predlog stane na sopstvenoj masi.** Ako je vežba bila preteška, pravilo bi htelo
> opterećenje manje od tvog tela — a tu nema šta da se skine. Predlog tada ostaje na
> „TM", a u rezimeu piše da sledeći put napreduješ kroz ponavljanja, ne kroz kilograme.

> **Zašto je RIR važan.** Iz razlike između ciljnog i stvarnog RIR-a sistem računa
> korekciju opterećenja za sledeći put. Pogrešan RIR = pogrešan sledeći trening. Ako
> nisi siguran, radije reci da je ostalo **manje** nego više: veći RIR znači da je bilo
> lakše, pa sledeći trening dobija veće opterećenje. Uz to serija sa RIR 4 u stimulativni
> volumen ulazi upola, a sa RIR 5 ne ulazi uopšte.

**Ekran se ne gasi dok trening traje.** Na ekranu treninga koji je u toku aplikacija traži od telefona da ne gasi
ekran, pa ga ne moraš otključavati pred svaku seriju; kad to uspe, piše na vrhu („Ekran ostaje upaljen dok traje
trening"). Prestaje kad završiš trening, izađeš sa ekrana, ili 15 minuta ne dodirneš ništa (da zaboravljen
trening ne troši bateriju). Radi samo preko HTTPS-a, a pregledač ga može da odbije (npr. štednja baterije):
tada se ekran gasi kao i obično, a trening radi bez greške. Na nekim verzijama iPhone-a zaključavanje u aplikaciji
sa početnog ekrana ne radi iako ga pregledač prihvata; oznaka na vrhu tada piše nešto što nije tačno.

**Pauza između serija.** Čim sačuvaš seriju na treningu koji je u toku, uz vrh ekrana se pojavi traka sa
vremenom pauze; ostaje zalepljena dok skroluješ do sledeće vežbe. Dugme sa zastavicom otvara cilj pauze
(1:30, 2:00, 3:00, 5:00 ili bez cilja), koji se pamti na tom telefonu. Kad cilj istekne, traka pozeleni i piše
„Pauza je istekla", a telefon jednom zavibrira ako to njegov pregledač dozvoljava (na iPhone-u vibracije
uglavnom nema); sat posle toga nastavlja da broji. Vreme se računa po satu, ne po otkucajima, pa pokazuje pravu
pauzu i kad je pregledač usporio ili uspavao karticu. Pauza se ne pamti: ako se stranica osveži, ili telefon izbaci
aplikaciju iz memorije dok je zaključan, traka nestaje i tek sledeća sačuvana serija pokreće novu pauzu.
Obaveštenje ne stiže dok je ekran zaključan: traka se gleda, ne sluša. Ne kreće dok ispravljaš završen trening,
a nestaje kad trening završiš ili izađeš sa ekrana. Ako čuvanje serije ne uspe, pauza ostaje (serija je ipak
odrađena), a novi pokušaj je vraća na nulu.

**Ploče i zagrevanje (složene vežbe sa šipkom).** Uz čučanj, potisak, mrtvo dizanje i slične vežbe ispod težine
piše koje ploče idu sa svake strane šipke, pa ne računaš napamet. Računa se sa šipkom od 20 kg (i piše se uz
ploče, da se vidi na čemu se računa) i pločama 25, 20, 15, 10, 5, 2,5 i 1,25 kg; ako se težina ne može sastaviti
iz njih, piše koliko po strani ostaje. Šipka i ploče se ne mogu podesiti: ako u tvojoj teretani šipka ima drugu
težinu, spisak ploča važi samo okvirno. Za težinu manju od same šipke ne piše ništa. Pregib i skull crusher su
takođe „sa šipkom", ali se rade lakom ili EZ šipkom, pa za njih nema ni ploča ni zagrevanja. Pre prve radne
serije složene vežbe sa šipkom predlaže se i zagrevanje: 40%, 60% i 80% radne težine (5, 3 i 1 ponavljanje),
zaokruženo na korak vežbe; kad je radna težina blizu same šipke, to je prazna šipka. To je uobičajena praksa, a ne
izmerena vrednost, i podsetnik je, a ne serija: zagrevanje se ne upisuje, ne ulazi u volumen i ne utiče na
progresiju. Nestaje čim sačuvaš prvu radnu seriju.

**Beleške.** Na ekranu treninga mogu da se pišu dve vrste beleški, slobodnog teksta do 500 karaktera, obe samo tvoje:

- **Uz trening** („Beleška o treningu", ispod zaglavlja): kako je prošao, šta je bolelo. Vidi se i u Istoriji, skraćena
  na dva reda.
- **Uz vežbu** („Dodaj belešku" u meniju sa tri tačke na kartici; sačuvana stoji na kartici): podešavanje sprave („sedište 4, pin 7"), napomena koja štiti rame. Pripada vežbi, a
  ne ovom treningu: pojavljuje se pri svakom treningu te vežbe, u ovom bloku i u svim sledećim. Kad vežbu zameniš
  drugom, važi beleška te druge vežbe (ako je ima), a ova ostaje sačuvana za dan kad se vratiš na nju.

Pišu se u svakom stanju treninga, i na završenom i na preskočenom. Nisu podatak o treningu: ništa ne preračunavaju
i ne otvaraju ispravku. Beleška se čuva tek na „Sačuvaj" (otkucano a nesačuvano se gubi pri izlasku sa ekrana), a
prazna beleška briše staru.

**Instalacija na početni ekran.** Kad se aplikacija otvori preko HTTPS-a (na računaru u kući: `scripts/local-https.sh`,
vidi README), u pregledaču izaberi „Dodaj na početni ekran" (Chrome: meni sa tri tačke; Safari: dugme za deljenje).
Ikona otvara aplikaciju bez trake pregledača. Aplikacija i dalje traži vezu sa serverom.

### 3. Završi trening

Dugme **„Završi trening"** na dnu. Tek tada se sve obračunava. Dok neka serija čeka slanje, dugme to piše i ne radi. Završen trening se ne
otvara ponovo, ali se pogrešna serija može ispraviti (vidi odmah ispod).

Ako neka vežba nema nijednu seriju, aplikacija prvo pita: „Nisi uradio Face Pull. Završi ipak?" **„Nastavi trening"**
te vraća, a **„Završi ipak"** završava bez nje.

Trening završen **bez ijedne serije** beleži se kao preskočen, a ne kao odrađen: nedelja ga više ne čeka, ali
iz nje se ne uče granice volumena, kao ni iz nedelje sa preskočenim treningom.

Ne moraš uneti sve serije koje plan traži; sistem računa sa onim što si stvarno uneo. Vežba
bez ijedne serije prenosi **planirano** opterećenje u narednu nedelju, ali i za nju važe
ista pravila: deload nedelja dobija 90% tog broja, a nedelja sa drugačijim opsegom
ponavljanja svoju težinu za taj propis.

### Ispravka završenog treninga

Na završenom treningu kartica vežbe pokazuje samo upisane serije: polja za težinu, saveta za unos i cilja po
seriji nema, jer nema šta da se unosi.

Na završenom treningu stoji dugme **„Ispravi trening"**. Ono otključava unos: serija se
menja olovkom, briše kantom, a nova se dodaje kao i dok je trening trajao. Svaka izmena se
upisuje odmah, ali ono što je završetak treninga izračunao — procena maksimuma, težina sledećeg
treninga, ocena umora nedelje — ostaje kakvo je bilo dok ne klikneš **„Sačuvaj ispravku"**. Tek
tada se sve izračunava iznova iz ispravljenih serija, a rezime se prikazuje pod naslovom
„Ispravka sačuvana". Ako ekran zatvoriš pre toga, izmene ostaju zapisane i ekran te na to podseća. Ako ih ne sačuvaš ni
posle toga, sistem ih sačuva sam pri sledećem startu, završetku ili preskakanju treninga u istom
bloku: ispravka se ne gubi kad se prozor zatvori.

Ispravka je moguća dok ništa nije izgrađeno na tim serijama:

- **Sledeći trening istog dana mora da čeka.** Dok nije počeo i nije preskočen, ispravka je moguća.
  Kad je počeo, njegova težina je već izračunata iz ovih serija; kad je preskočen, nedelja je
  zatvorena bez njega. Ako ga vratiš na plan, ispravka je opet moguća.
- **Trening iz poslednje nedelje bloka** ispravljaš dok blok ima još neodrađenih treninga. Čim se
  poslednji odradi ili preskoči, sledeći blok se generiše iz procena i ispravka više nije moguća,
  pa se poslednji trening bloka ne može ispraviti nikad.
- **Ako je nedelja zatvorena, ona se računa ponovo.** Ocena umora se izračunava iznova, a granice
  volumena uzimaju nazad ono što je ta nedelja pomerila, pa je računaju iz ispravljenih serija. Ne
  računa se dvaput.
- **Deload koji je već povučen ostaje.** Ako ispravljene serije ne bi dale toliki umor, sledeća
  nedelja se ne vraća: već je prepisana, a možeš da si je pogledao. Ekran to kaže. Obrnuto, ako
  ispravka podigne umor preko praga, deload se uvodi kao da je tako bilo od početka (ako sledeća
  nedelja nije počela i blok ranije nije povukao deload).
- **Trening završen pre ove mogućnosti ispravlja se samo kao istorija.** Za njega ne postoji zapis koji
  bi vezao njegovu procenu i pomeraj granica za njega, pa se menja samo zapis serija i ono što se iz
  njega čita (istorija, statistika). Težine sledećih treninga i ocena nedelje ostaju. Ekran to kaže, i ne
  nudi „Sačuvaj ispravku".

---

## Korak 6 — Rezime posle treninga

Odmah po završetku dobijaš karticu **„Trening završen"** i to je najkorisniji ekran u
aplikaciji. Na vrhu je zbir: broj serija, tonaža (težina puta ponavljanja, sa telesnom masom kod
vežbi koje je nose) i vreme **od prve do poslednje serije**. Zagrevanje pre prve serije nije u tom vremenu, a
vreme ne piše kad je serija samo jedna, kad su sve upisane za manje od pola minuta, ili kad između prve i poslednje ima
više od pet sati. Ispod stoji **„Prošli put (nedelja 2): 15 serija, 5.100 kg"**: poslednji odrađen trening istog
dana u istom bloku, sa razlikom u tonaži. U deload nedelji poređenja nema, a ni posle nje se ne poredi sa njom,
jer je deload namerno lakši.

Za svaku vežbu piše:

- **nije odrađeno** — vežba nema nijednu seriju.

- **e1RM** — procenjeni maksimum iz najbolje serije tog dana. Vežba čije su sve serije bile
  daleko od otkaza (RIR 4 ili 5) ili duže od 12 ponavljanja nema ovu oznaku, kao ni vežba na vreme.
- **Rekord** — oznaka ako je to novi lični rekord.
- **Sledeće** — opterećenje predloženo za istu vežbu u narednoj nedelji, sa razlikom prema
  težini koju si podigao (a za vežbu bez ijedne serije — prema onoj koja je bila planirana):
  `102,5 kg ↑ +2,5` kad raste, `90 kg ↓ −10` pred deload, bez strelice kad se zadržava. Ako u bloku nema naredne nedelje, oznake nema — sledeći blok
  svoje težine izvodi iz procene maksimuma. Vežba na vreme je nema ni posle deload-a u kome težina nije bila planirana;
  tada je vidiš kad otvoriš sledeći trening.

Rekord i strelica nadole mogu da stoje na istoj vežbi. Rekord je jedna, najbolja serija, a predlog je ceo
trening i ono što traži sledeća nedelja. Kad je razlog poznat, piše ispod: serije su imale manje ponavljanja ili
rezerve od propisa, sledeća nedelja traži više ponavljanja ili veću rezervu, ili je današnja procena mnogo iznad
ranijih pa predlog još polazi od ranije. Pred deload razlog je u poruci iznad spiska.

Povremeno se pojave i posebne poruke:

**„Nedelja N je deload."** — sledeći trening ovog dana je u rasterećenju, pa strelice nadole nisu korak nazad.

**„Predlog serija je prilagođen za ostatak nedelje."** — ovaj trening je promenio nedeljni
volumen, pa su treninzi koji tek predstoje dobili nov broj serija. Uz svaku promenu piše mišić
zbog kog je napravljena; oznaka **„pun trening"** znači da bi taj trening bez nje nosio više od
~11 serija tog mišića (vidi „Granica po treningu"), pa je spušten iako nedelja možda još nije
na cilju.

**„Nedelja N je pretvorena u deload."** — sistem je iz upravo završene nedelje izmerio
dovoljno umora da rasterećenje pomeri unapred. Serije su prepolovljene, opterećenje spušteno
na 90% onoga što si stvarno koristio, a ciljni RIR podignut za dva. Vežbi na vreme se prepolovljuju samo
serije, a trajanje i težina ostaju. Ako je blok već imao planirani deload, on otpada —
mezociklus nosi jedno rasterećenje. Zato se deload unapred povlači **najviše jednom po bloku**.
Ako umor stigne i posle njega, blok ide do kraja bez drugog deload-a, a sledeći blok kreće
od novog propisa.

**„Blok X od Y je otvoren."** — završio si ceo blok dugoročnog plana, pa je sledeći
generisan odmah, od tvojih sadašnjih 1RM vrednosti, i već je aktivan.

### Kad je blok gotov

Posle poslednjeg treninga poslednjeg bloka ekran **„Trening"** pokazuje rezime bloka: koliko je treninga
odrađeno i preskočeno, broj serija i tonažu, i za svaku vežbu koliko je snaga porasla ili pala. Uz broj pišu i dve
serije iz kojih je izračunat, npr. „Nedelja 1: 100 kg × 8, RIR 1 → nedelja 5: 105 kg × 8, RIR 1". Porede se
**najbolje serije dve nedelje**, i to samo ako imaju **sličan broj ponavljanja** (ili istu težinu, kod izolacija preko
12 ponavljanja), iz što udaljenijih nedelja. 107,5 kg × 12 i 110 kg × 8 se zato ne porede: obe su po planu, a računica
bi pokazala pad. Vežbe bez takvog para se samo broje. Deload se ne poredi. Jedno poređenje ume da odstupi nekoliko
procenata, pa malu razliku ne čitaj ni kao napredak ni kao pad. Kod vežbi sa telesnom masom i ona ulazi u broj; ako
se tokom bloka promenila, piše uz obe serije.

**Rekordi** su vežbe na kojima je najbolja serija bloka oborila maksimum koji je do nje važio: onaj od pre bloka, ili
veći koji si u međuvremenu upisao rukom ili iz test-serije. Vežba koja pre te serije nije imala nikakav maksimum nije na
spisku, jer je to polazna tačka.

Ispod stoji **„Napravi sledeći plan"**, koji otvara čarobnjak. Pošto je stari plan odrađen, za njegovo gašenje se tada
ne pita. Isti rezime stoji i u pregledu svakog završenog bloka **tekućeg plana** na strani „Plan". Kad napraviš nov
plan, rezime starog se više ne otvara; njegovi treninzi ostaju u Istoriji.

---

## Korak 7 — Statistika

Ekran **„Statistika"** otvaraš sa profila (**„Profil"** → **„Statistika"**) i ima pet celina. Dok nemaš nijedan plan ni rekord, umesto njih
stoji prazan ekran. Pre prvog treninga podatke imaju samo e1RM trend i lični rekordi, i to za vežbe čiji si
maksimum uneo; ostalo se puni kad počneš da treniraš.

**e1RM trend.** Biraš vežbu iz padajućeg spiska: prvo su one koje imaju maksimum, od poslednje rađene,
pa ostale, koje ga još nemaju. Dobijaš grafik procenjenog maksimuma kroz
vreme, poslednju vrednost i promenu od prve vrednosti na grafiku. Ako je poslednja vrednost uneta ručno, piše **„Poslednji maksimum (unet)“**. Ovo je glavna mera napretka.
Procena postoji samo za serije **do 12 ponavljanja i sa RIR-om do 3** — dalje od otkaza
formula nije pouzdana, pa se ne beleži. Izolacija kojoj si u svom šablonu dao više ponavljanja zato procenu daje samo iz
serija do 12; napredak na njoj se vidi u ponavljanjima na istoj težini. Grafik prikazuje svu istoriju, uključujući i starije
naduvane vrednosti ako ih ima; plan ih ne koristi (vidi „Start novog bloka").

**Nedeljni volumen.** Za izabrani mezociklus i nedelju, po mišićnim grupama: koliko si
stimulativnih serija odradio i gde to pada u odnosu na tvoje granice.

- **MEV** — procena minimuma koji još donosi rast
- **MAV** — naučena ciljna vrednost mišića
- **MRV** — procena plafona preko kog oporavak ne stiže

Marker cilja prati **nedelju**, a ne MAV. U bloku hipertrofije nedelja sa više serija od
osnovne gađa iznad MAV-a (do MRV-a), a nedelja sa manje serija ispod njega; u linearnom bloku
to su nedelje 4 i 5, odnosno prva. Blok snage polazi od sredine između MEV-a i MAV-a, jer teže
serije koštaju više oporavka, pa i njegove najobimnije nedelje ostaju oko MAV-a. Blok održavanja
cilja MEV. Kada se razlikuju, u redu piše i jedno i drugo: `cilj ove nedelje 22
(MAV 16)`. U deload nedelji cilja nema — manji volumen je tamo namera.

**Rame se prati po glavama**: prednji, bočni i zadnji deltoid imaju svaki svoje granice.
Prednji i zadnji deltoid broje samo direktan rad (potisak iznad glave, odnosno Rear Delt Fly i
Face Pull), a minimum im je **nula**: potisci za grudi rade prednji deltoid, a veslanja zadnji,
pa direktan rad za njih nije obavezan nego dodatak. Bočni deltoid gradi samo bočno podizanje
(potisak iznad glave mu daje pola serije), pa ga ugrađeni šabloni imaju bar dva puta nedeljno.
Gde u treningu nije bilo mesta, ustupili su trbuh ili listovi. Na sva tri Full Body šablona (2, 3 i 4 dana)
nijedan nivo nema vežbu ni za trbuh ni za listove, kao ni početnik na Push/Pull/Legs (3 dana).
**Leđa se prate po glavama**: latovi (vertikalno povlačenje: zgib, Lat Pulldown, Straight-Arm
Pulldown) i gornja leđa (veslanje; mrtvo dizanje, rumunsko i Face Pull daju pola serije). Svaka
glava broji samo svoj direktan rad: veslanje ne puni latove, a zgib ne puni gornja leđa. Za srednji
nivo je MEV 5, MAV 9 i MRV 15. **MRV ima izvor, a MEV i MAV nemaju.** Prema sažetku članka o
leđima na rpstrength.com (ceo tekst nije čitan), pri četiri treninga leđa tipičan MRV je oko 30
serija, otprilike pola vertikalnog povlačenja i pola veslanja, a posebne granice za latove i gornja
leđa ne daje; MEV i MAV su zato polovina nekadašnje zbirne grupe (10 i 18), što je odluka o modelu,
ne podatak. Opružači
nisu zasebna glava: za njihove granice nema izvora, a mrtvo dizanje ih već broji (pola serije) u
gornjim leđima. Naučene granice leđa prešle su na obe glave kao polovina pomaka od podrazumevane
vrednosti.

Boja trake govori da li si ispod, u zoni ili iznad. **Ne broji se svaka serija isto**:
serija sa RIR 0–3 (ili do otkaza) ulazi cela, RIR 4 ulazi upola, a serija dalja od otkaza
donosi zamor ali ne i volumen. Serija na vreme (plank) ulazi cela:
računa se u to koliko je volumena nedelja imala, a o naporu i snazi ne govori ništa. Granice se **uče iz tvojih podataka** — posle svake završene
nedelje pomeraju se najviše za jednu seriju, i najviše 50% od podrazumevane vrednosti.
Dugme **„Vrati podrazumevane granice"** poništava naučeno.

> Oba pravila su opreznija nego što istraživanja tvrde. Granica brojanja dolazi iz priručnika
> („minimalno RIR 4"). Novija istraživanja nalaze da rast mišića sa procenjenom rezervom opada
> postepeno, a ne stepenicom (Robinson i sar. 2024). Uz izjednačen volumen, otkaz i serija blizu
> otkaza daju sličan rast (Refalo i sar. 2023), ali te studije ne govore o seriji sa četiri ili
> pet ponavljanja u rezervi. Trenažne nedelje ne idu preko RIR 3, pa se serija odrađena po planu
> tamo uvek broji cela. Deload bloka snage propisuje RIR 4, pa se tamo i serija po planu broji
> upola.
>
> Ni MEV, MAV i MRV nisu izmerene vrednosti, nego polazna procena iz priručnika koju aplikacija
> dalje uči. Za glave ramena priručnik nema procenu, pa su granice prednjeg, bočnog i zadnjeg
> deltoida procene Renaissance Periodization za srednji nivo. Pregled istraživanja o dozi volumena nalazi da hipertrofija raste sa nedeljnim serijama
> uz opadajući prinos, bez jasnog plafona u ispitanom opsegu, a da se snaga zasiti mnogo ranije
> (Pelland i sar. 2025). MRV je zato zaštita oporavka koju aplikacija poštuje, a ne granica
> preko koje rast prestaje.

Svaka granica uči iz onoga što njoj pripada. **MRV** (plafon oporavka) čita umor: rezervu u
RIR-u, otkaze i pad snage. **MAV** i **MEV** čitaju **napredak** — da li je ono što dižeš
poraslo u odnosu na poslednju uporedivu nedelju. Snaga se čita iz **dve uporedive nedelje
zaredom**, kao njihov prosek: „raste" znači da je prosek dva čitanja bar +2,5%, „pada" da je
najviše −2,5%, a „stoji" sve između. Nedelja od +3% pa nedelja od −3% je dakle „stoji".
Jedna nedelja je pretežno šum: pogrešno procenjena rezerva za jedno ponavljanje pomera
procenu maksimuma za oko 2,4%, a i sam maksimum varira iz dana u dan više nego što
vežbač u nedelji stvarno napreduje.

| Nedelja | Šta se pomera |
|---|---|
| na cilju, a snaga raste | ništa — cilj radi |
| na cilju, a snaga stoji | cilj gore (premalo stimulusa za toliko rada) |
| na cilju, a snaga pada | cilj dole |
| na minimumu, a snaga raste | minimum dole (toliko je bilo dovoljno) |
| na minimumu, a snaga pada | minimum gore |

Serija preko 12 ponavljanja ne daje procenu maksimuma, pa se izolacija sa višim opsegom (iz tvog
šablona, ili iz ranije napravljenog bloka) poredi drugačije: **na istoj težini**, po ponavljanjima plus rezervi. Više ponavljanja na
istoj težini je rast snage, i to baš onoliki koliki bi rekle dve procene. Bez toga bi mišići
koje treniraju samo takve izolacije prestali da uče granice.

Blok **održavanja** ne uči ništa od ovoga: nedelja je obračunata, ali granice ostaju gde su bile
(vidi „Održavanje" u koraku 2 pravljenja plana). Izmereno nad pravilom: nedelja na MEV-u sa umorom
spustila bi MRV za jedan, a nedelja na MEV-u u kojoj snaga raste dve nedelje zaredom po 4% spustila
bi MEV.

Nedelja koja nema sa čim da se uporedi — prva u bloku, ili ona čija se ponavljanja ne
poklapaju sa prethodnom, ili, kod izolacije, nedelja posle koraka težine — **ne pomera** ni
cilj ni minimum. Ne pomera ni nedelja **posle** nje, jer joj fali prethodno čitanje: zato
snaga prvi put deluje u trećoj nedelji bloka, a preskočena nedelja ućutkuje i dve posle sebe. Ranije je granice pomerao
osećaj serija (RIR), ali to je iskaz o **težini tegova**, a nju već ispravlja progresija:
lagana nedelja je značila i teže tegove i više serija, iz istog podatka.

**Nedeljna tonaža.** Zbir `težina × ponavljanja` po nedeljama, sa označenim deload
nedeljama. Vežbe koje diže sopstvena masa ulaze sa **ukupnim** opterećenjem (telo + dodato),
ne samo sa onim što je dodato — inače bi trening od četrdeset zgibova sabirao nulu.
Vežbe na vreme u tonažu ne ulaze.

> **Kretanje tonaže kroz blok prati model, ne samo napredak.** U linearnom bloku serije rastu
> ka kraju, pa tonaža raste i bez toga da si jači; u obrnutom je prva faza teška i kratka, a
> volumen dolazi pred kraj. Stariji linearan raspored („Linearan (stari)") radi obrnuto:
> propis ide sa **60 ponavljanja rada** u drugoj nedelji na **24** u petoj, pa tonaža tamo pada
> iako sve ide po planu.
>
> Tonaža se poredi **sa istom fazom prethodnog bloka**, ne sa prethodnom nedeljom. Jedino u
> **ravnom** bloku, gde je propis svake nedelje isti, rast iz nedelje u nedelju zaista znači
> da si jači.

**Kroz sve blokove.** Nedeljni volumen i nedeljna tonaža iznad gledaju jedan blok. Ova celina gleda sve:
tonažu ili serije po **kalendarskim nedeljama** (od ponedeljka), kroz sve planove i blokove. Biraš opseg
(8 nedelja, 6 meseci, godinu dana, sve) i meru: tonaža, serije ukupno, ili serije jednog mišića.

- **Granice blokova su označene.** Iznad nedelje u kojoj počinje novi blok piše njegovo ime (i plan, kad ga
  ime bloka već ne sadrži); u prvom redu opsega stoji i blok koji je počeo ranije. Nedelja pripada bloku sa najviše njenih serija. Pad na granici bloka nije gubitak snage: drugi
  blok ima drugi propis, pa se ne poredi nedelja sa nedeljom nego blok sa blokom.
- **Deload je označen**, a nedelja bez ijednog treninga stoji kao prazan red: pauza se vidi kao pauza. Nedelje
  pre prvog treninga u opsegu se ne prikazuju.
- Serije se broje kao u nedeljnom volumenu (RIR do 3 cela serija, RIR 4 pola, dalje ništa), a mišić dobija svoj
  deo serije (potisak za grudi daje grudima celu, tricepsu pola). Tonaža nosi telesnu masu kao i iznad.
- Nedelja se određuje po tome kad je serija podignuta, ne po nedelji plana ni po tome kad je trening
  završen: serija podignuta u nedelju uveče ostaje u toj nedelji i kad trening završiš u ponedeljak.
  Nedelje se računaju po UTC-u, pa serija upisana u prvim satima ponedeljka po lokalnom vremenu (do 1 ili 2
  ujutru) može da upadne u prethodnu nedelju.
- **Poslednji red je tekuća nedelja** i nosi oznaku „u toku": njen zbir je delimičan, pa nije pad.
- **Ovde nema ciljeva ni granica volumena** (MEV, MAV, MRV): oni se uče i važe po bloku, pa se čitaju iznad.

**Lični rekordi.** Po vežbi: najbolji e1RM i najveća podignuta težina, svaki sa svojim datumom. Uz maksimum koji si
upisao ručno piše **„Uneto“**, a uz ono što je došlo iz serije **„Postignuto“**. Uz
test-seriju sa strane „Poznati maksimumi“ stoji dan kad si je prijavio. Za vežbe
sa sopstvenom masom su oba broja ukupno opterećenje, i tako i piše ispod njih.

---

## Korak 8 — Profil, podešavanja i vežbe

Ekran **Profil** je pregled i raskrsnica. Na vrhu su tvoja slika, ime i email, a desno dve
ikonice: **olovka** vodi na izmenu podataka, **zupčanik** na podešavanja naloga. Ispod
imena stoje pročitani podaci (uzrast, masa, visina, nivo, pol) — prikazuju se samo ona koja
su popunjena. Pod njima je **Pregled** sa četiri dugmeta: **Statistika**, **Istorija**,
**Vežbe**, **Šabloni**.

### Izmeni profil (olovka)

**Slika profila.** „Promeni sliku" bira fajl sa telefona. Prihvataju se JPEG, PNG i WebP, do
2 MB. Slika se čuva odmah po izboru, ne čeka „Sačuvaj". „Ukloni sliku" je vraća na krug sa
prvim slovom imena.

**Ime.** Stoji kao naslov profila. Ako ga ostaviš prazno, piše email.

**Podaci o tebi.** Pol, uzrast, telesna masa, visina, nivo iskustva. Telesna masa se od ove
verzije koristi i kao opterećenje: od nje se računa koliko zgib ili sklek zaista diže.
Promena mase važi za treninge koji tek dolaze — serije koje su već upisane čuvaju masu
kakva je bila tog dana, da promena u profilu ne bi naknadno menjala istoriju. Masa i nivo se menjaju
kroz vreme — drži ih ažurnim. Izmena **ne dira blok koji je već generisan**; primenjuje se
na sledeći koji se napravi.

### Podešavanja (zupčanik)

**Izgled.** Tema aplikacije: **Kao sistem** (podrazumevano; prati svetli ili tamni režim uređaja), **Svetla** ili
**Tamna**. Menja se odmah i važi samo za taj uređaj: izbor se čuva u pregledaču, ne na nalogu, pa se na drugom
uređaju bira posebno. Pri otvaranju se tema primeni pre nego što se išta nacrta, da se na tamnom telefonu ne vidi
kratak bljesak svetle teme; boja trake pregledača prati temu, a grafikon u statistici se nacrta ponovo. Tamna tema
nije samo obrnuta svetla: tekstovi i pozadine su birani i izmereni da ostanu čitljivi (vidi
`docs/features/dark-theme.md`).

**Lozinka.** Trenutna + nova + potvrda. Promena lozinke **odjavljuje sve ostale uređaje**.
Potvrda nije formalnost: na serveru bez pošte greška u kucanju znači trajan gubitak naloga.

**Prijava otiskom ili licem.** Kartica postoji kada server zna svoju adresu (na javnom sajtu to je domen). Upiši
trenutnu lozinku i dodirni **„Dodaj ovaj uređaj"**: telefon traži otisak ili lice i pamti ključ (passkey) za ovaj
sajt. Od tada na ekranu za prijavu stoji **„Prijavi se otiskom ili licem"**, bez kucanja adrese. Otisak i lice ne
napuštaju telefon; server čuva samo javni ključ. Lozinka i dalje radi.
Dodatih uređaja može biti najviše 10; **„Obriši"** (pa **„Potvrdi brisanje"**) uklanja uređaj sa naloga, a ključ koji
je ostao na telefonu možeš da obrišeš i u njegovim podešavanjima. **Nova lozinka preko „Zaboravljena lozinka?" briše sve
uređaje**, pa ih posle toga dodaj ponovo; promena lozinke iz Podešavanja i promena adrese ih zadržavaju, pa ako sumnjaš
da neko zna tvoju lozinku, obriši uređaje koje ne prepoznaješ (brisanje ne odjavljuje prijavu koja je na tom uređaju već
otvorena; to radi promena lozinke). Telefon posle
promene adrese i dalje prikazuje staru adresu uz ključ, ali prijava radi.

**Email adresa.** Prikazuje se samo kada server šalje poštu. Upiši novu adresu i trenutnu lozinku: na **novu**
adresu stiže link, a na **trenutnu** upozorenje da je promena zatražena (da stigneš da reaguješ ako nisi ti).
Promena važi tek kad otvoriš link, upišeš lozinku naloga i potvrdiš; link važi **24 sata**. Potvrda
**odjavljuje sve uređaje**, a ti se prijavljuješ novom adresom; na staru stiže obaveštenje da je promenjena.
Dok promena čeka, kartica pokazuje „Čeka potvrdu" sa upola skrivenom novom adresom i dugme **Otkaži**; nov
zahtev zamenjuje stari (stari link prestaje da važi), ali tek 2 minuta posle prethodnog: ranije server odgovara
porukom da je link upravo poslat. Ako je nova adresa već nalog nekog drugog, ekran izgleda isto kao za slobodnu, a
upozorenje na trenutnu adresu stiže, ali link na novu ne stiže: tako ne otkriva koje adrese imaju nalog. Nova
lozinka (preko „Zaboravljena lozinka?" ili promenom) poništava link promene i skida adresu koja čeka.

**Odjava.** Gasi prijavu na ovom uređaju. Podaci ostaju na nalogu. Ako neke serije još nisu poslate, aplikacija ih
prvo pošalje; ako ne uspe, pita pre nego što ih obriše sa uređaja. Kad prijava sama istekne, serije ostaju i šalju se
posle ponovne prijave **istim** nalogom.

**Moji podaci.** „Preuzmi podatke" daje fajl `strength-planner-podaci.json` sa podacima koje baza
aplikacije čuva uz tvoj nalog: nalog, profil (sa slikom), planovi, treninzi, serije, maksimumi,
beleške, šabloni, sopstvene vežbe i dodati uređaji za prijavu otiskom (naziv, vreme, bez ključeva). Lozinka i podaci kojima se proverava prijava nisu u fajlu. Nisu ni
zapisi servera (IP adresa i vreme zahteva): za njih piši na kontakt adresu iz politike privatnosti.

**Privatnost.** Otvara politiku privatnosti: koji se podaci čuvaju, zašto, koliko dugo, ko ih drži i
kome se pišeš sa zahtevom.

**Koliko traje prijava.** Ostaješ prijavljen dok koristiš aplikaciju. Posle **1 sata bez ijednog
dodira** aplikacija sama odjavljuje, i to važi i kad je zatvorena i kad trening traje: sledeće otvaranje
traži prijavu i posle nje vodi na Trening, ne na ekran na kome si stao. Serije koje su čekale na
telefonu (bez veze) ostaju i šalju se posle prijave na isti nalog. Sa otiskom ili licem (Podešavanja)
ponovna prijava je jedan dodir. Dok koristiš aplikaciju istek ne postoji; ona sama obnovi prijavu i
upiše seriju, i kad trening u teretani bez signala potraje (server prijavu drži 4 sata, a telefon te
računa kao aktivnog dok ga dodiruješ). Prijava se gasi i odjavom ili promenom lozinke.

**Brisanje naloga.** Nepovratno. Traži **trenutnu lozinku i otkucanu reč `OBRIŠI`** —
lozinka štiti od nekoga kome je telefon ostao otključan, otkucana reč od tebe samog. Briše
nalog, profil, sve planove i odrađene treninge, maksimume, sopstvene vežbe i šablone. Nema
načina da se to vrati. Na serveru koji pravi rezervne kopije obrisani podaci ostaju u šifrovanim
kopijama dok one ne isteknu.

### Istorija (dugme na profilu)

Svaki završen i preskočen trening, kroz **sve planove i blokove**, od najnovijeg, grupisan po mesecima.
Neke celine statistike čitaju jedan blok, a ekran „Plan" tekući, pa je blok koji se završio nestajao iz vida; ovde ostaje
sve dok ne obrišeš plan. Po treningu piše dan, plan i nedelja, broj serija, tonaža (težina × ponavljanja,
sa telesnom masom za vežbe koje je nose) i vežbe koje su imale serije. Dodir otvara trening kao i svaki
drugi, uključujući ispravku ako je još moguća. Spisak se učitava po 20, dugme „Učitaj još" nosi dalje.

Kad tačan dan nije poznat, piše se samo nedelja, ne izmišljen datum: preskočen trening nema ni jednu seriju, a
odrađen trening se datira po svojoj poslednjoj seriji, i kad „Završi" stisneš tek sutradan. Preskočen
trening se nikad ne piše kao da je u budućnosti.

### Vežbe (dugme na profilu)

Ceo katalog, **jedan red po vežbi**. U redu stoje naziv, oznake, mišićne grupe i korak
opterećenja.

**Korak opterećenja** je najmanji skok težine dostupan za tu vežbu. Podrazumevano se izvodi
iz sprave (šipka 2,5 kg, bučice 2 kg, mašina 5 kg), ali ako tvoja teretana ima druge tegove,
promeni ga ovde (0,5; 1; 1,25; 2; 2,5; 5 ili 10 kg). Izmenjene vežbe nose oznaku
„izmenjeno" i dugme za povratak na podrazumevano. **Ovo je jedno od korisnijih
podešavanja** — pogrešan korak znači da ti sistem predlaže težine koje ne možeš da složiš.

**Sopstvene vežbe** nose oznaku „tvoja". Dugme **„+"** u zaglavlju otvara formu za novu:
naziv, tip (složena / izolaciona / na vreme), oprema, primarna mišićna grupa i opciono sekundarne
(svaka se u volumenu broji kao pola serije). Vežba ulazi u nedeljni volumen i može joj se
dodeliti 1RM, osim kad je na vreme.

Na svojoj vežbi imaš i dva dugmeta:

- **„Izmeni"** menja naziv, opremu i mišiće. Izmena važi svuda gde vežba već stoji, i u odrađenim treninzima: nov naziv, a
  stare serije se u volumenu broje mišićima koje sada izabereš. Ako promeniš mišiće, serije u treninzima koji čekaju se
  ponovo raspoređuju, osim kad blok prati tvoj šablon. Granice volumena koje je sistem do tada naučio se ne računaju
  ponovo. **Tip** možeš da ispraviš samo dok vežba nije ni u jednom planu ili šablonu, jer su po njemu propisana
  ponavljanja ili trajanje; isto važi za prelazak na vežbu bez tereta (oprema „Telesna masa") i sa nje. Za drugi tip napravi novu vežbu.
- **„Arhiviraj"** sklanja vežbu iz ponude: više se ne nudi za dodavanje u trening, zamenu, šablon ni nov maksimum. Ništa se
  ne briše. Odrađeni treninzi i statistika je i dalje pokazuju, a plan i šablon u kojima već jeste je zadržavaju dok je sam
  ne ukloniš. Arhivirane stoje na dnu istog ekrana, sa dugmetom **„Vrati"**. Naziv arhivirane vežbe ostaje zauzet.

Vežbe iz kataloga se ne menjaju i ne arhiviraju; njima podešavaš samo korak opterećenja.

Pretraga radi nad istim spiskom u koji dodaješ, pa pre dodavanja proveri da vežba već ne
postoji pod drugim imenom.

### Poznati maksimumi, kasnije

Maksimume ne unosiš samo pri registraciji. Ekran **„Poznati maksimumi"** nema stavku u
navigaciji ni karticu na profilu: otvara se adresom `/onboarding`, dugmetom iz napomene na
ekranu „Trening" kad nekoj vežbi bloka maksimum fali ili je star, ili dugmetom na tek
napravljenom planu. Ažuriraj ih kad napreduješ —
sledeći blok kreće od novih brojeva.

---

## Nedeljni ritam (kako ovo izgleda u praksi)

Kad je sve podešeno, korišćenje je kratko i uvek isto:

**Pre treninga** — otvori „Trening", nađi onaj sa oznakom „Sledeći trening", klikni.

**U teretani** — „Započni trening", pa posle svake serije: težina, ponavljanja, RIR,
„Dodaj seriju". Telefon ostaje otvoren dok ne završiš.

**Posle treninga** — „Završi trening", pogledaj rezime: da li je nešto rekord, koliko je
predloženo za sledeći put.

**Trening koji preskačeš** — otvori ga i klikni „Preskoči ovaj trening", da nedelja ne bi
ostala da ga čeka. Vraća se dugmetom „Vrati na plan".

**Na kraju nedelje** — otvori „Profil" → „Statistika" i proveri volumen: da li su mišićne grupe u zoni
oko MAV-a. Ako je nešto stalno ispod MEV-a, u sledećem bloku uzmi šablon sa više dana ili
dodaj vežbu za tu grupu.

**Na kraju bloka** — ako blok ima deload nedelju (ravan blok početnika je nema), odradi je
kako je propisana (lakše je namerno, to nije gubljenje vremena). Zatim: ako plan ima sledeći blok, on se otvara sam. Posle poslednjeg bloka ekran
„Trening" pokazuje šta je blok doneo i dugme **„Napravi sledeći plan"** — startna opterećenja se povuku iz
procena koje su nastale tokom prethodnog bloka.

---

## Pravila koja sistem primenjuje

Ovo je jezgro aplikacije. Ne moraš ga znati da bi je koristio, ali objašnjava zašto brojevi
izgledaju kako izgledaju.

**Opseg prati vežbu.** U bloku snage glavna dizanja — složene vežbe koje podnose nizak opseg —
idu na 3–6, a složene vežbe na jednoj nozi ili bez načina da se doda teret ostaju na 8–12.
Izolacije idu na 8–12 u svakom bloku. Ciljni RIR je isti za sve, jer on govori koliko nedelja
treba da bude teška.

**Radna težina.** Progresija polazi od **najteže** težine koju si podigao u tom treningu, a
ne od proseka svih serija. Lakše serije ulaze u račun samo ako su išle do otkaza (ili na
RIR 0): otkaz na lakšoj težini važi i za težu. Isto pravilo određuje i osnovu deload-a.

**Posle deload-a.** Deload je pauza, ne korak nazad: nedelja posle njega nastavlja od
težine zarađene u poslednjoj trenažnoj nedelji, a ne od olakšanih deload serija.

**Dupla progresija.** Prvo rasteš u ponavljanjima ka vrhu opsega, pa tek onda u težini.
Kad **sve** serije jedne vežbe stignu do vrha opsega, sledeći put dobijaš **jedan korak**
više težine. Korak dolazi i kada su serije na vrhu išle do otkaza: sledeći trening kreće
od dna opsega, a to je dovoljno rezerve. Izuzetak je opseg **uži od ciljnog RIR-a** —
nedelja intenziteta snage (3–4 sa RIR 3) ili fiksan broj ponavljanja iz ličnog šablona
(5×5 sa RIR 2) — gde otkaz na vrhu zadržava težinu, a korak nosi samo rezerva. Vrh opsega
nikad ne spušta opterećenje.

**Korak mora da stane u ono što serija može.** Povratak sa vrha na dno opsega plaća korak
težine: iz 8–12 sa RIR-om 1 može oko 13% više, pa korak šipke od ~19 kg naviše staje i pravila
iznad važe bez izmene. Lak teg je drugačiji: korak od 2 kg na bučici od 8 kg je 25%, skok posle koga bi po Epley-u
ostalo tri-četiri ponavljanja, pet ispod dna opsega. Tako je kod bučica do 14 kg, sajle do 17,5 kg i mašine do 35 kg. Tada korak dolazi tek kad ga **kapacitet**
svake serije upija: ponavljanja plus rezerva koja je zaista ostala (za taj primer 17 uz RIR 1,
ili 15 uz RIR 3), i kartica pokazuje baš taj cilj ponavljanja. Kome je to previše, može da izabere finiji korak na
ekranu „Vežbe", ako mu ga stalak nudi. Težina između dva koraka (npr. 9 kg na koraku od 2 kg) ide na sledeću
koju stalak ima, 10 kg, pa za taj manji skok dovoljno je manje ponavljanja. Do tada težina čeka i ne pada, a ekran to kaže. Kad
korak dođe, ide na sledeću težinu koju stalak ima — ne korak i korekcija povrh njega, jer bi je
zaokruživanje na lakom tegu pretvorilo u drugi ceo korak.

Ovo važi za opseg bar onoliko širok koliko je ciljni RIR. Uzak ili fiksan propis (5×5, 11–12 sa
RIR 2) zadržava pravilo iznad na svakoj težini: tamo su ponavljanja propis, a korak nosi
rezerva. Na lakom tegu takav propis i dalje uzima grub korak (fiksnih 12 na 8 kg → 10) — tu je
lek finiji korak na ekranu „Vežbe" ili opseg umesto fiksnog broja.

**Sopstvena masa je opterećenje.** Zgib, sklek i iskorak nose deo tvoje telesne mase: 100%,
64% i 85% redom. Sve računice — korekcija, procena maksimuma, deload, tonaža — rade sa
**ukupnim** opterećenjem, a prikazuje se i unosi ono što je *dodato*. Zato zgib sa +10 kg
uz korekciju od 4,9% ne dobija 0,5 kg nego 4,4 kg: procenat se meri na celom poslu, ne na
pojasu. Kada pravilo traži manje od tvog tela, predlog stane na sopstvenoj masi — dalje se
napreduje ponavljanjima. Plank nema udeo, jer se radi na vreme, i ne koristi ga nijedan ugrađen šablon.

**Vežba na vreme ne govori ništa o snazi.** Epley važi za ponavljanja, pa serija u sekundama ne ulazi u procenu
maksimuma, rekorde ni ocenu umora. Broji se samo kao cela serija nedeljnog volumena za svoj mišić. Granice volumena iz
nje ne čitaju ni napor ni snagu, ali je broje: ako isti mišić treniraš i ponavljanjima, izdržaji pomeraju volumen na
kome se te serije ocenjuju. Mišić koji treniraju samo izdržaji ne pomera svoje granice. Broj serija ide po istom pravilu kao i drugde (talas kroz blok, polovina u deload-u), a propisanih 30–60 s je
polazna procena, ista za svaki cilj, koju menjaš u svom šablonu.

**Korekcija po RIR-u.** Sledeće opterećenje se koriguje za onoliko koliko po Epley-u vredi
razlika između prosečnog i ciljnog RIR-a, ograničeno na **±10%**:
`(prosečan RIR − ciljni RIR) / (30 + sredina opsega + ciljni RIR)`. Lakše nego traženo →
težina raste; teže → pada. Jedno ponavljanje rezerve vredi manje opterećenja u dužoj seriji:

| Propis | Jedan RIR vredi |
|---|---|
| snaga 3–6, RIR 2 | 2,7% |
| hipertrofija i izolacije 8–12, RIR 1 | 2,4% |
| izolacija 10–20 iz ličnog šablona, RIR 1 | 2,2% |

> Priručnik kaže da je jedno ponavljanje „otprilike 2–3%" opterećenja, i tabela ostaje u tom
> rasponu. Ravnih 3% za svaku vežbu, gornja ivica raspona, lakoj seriji izolacije je davalo
> oko 40% veću korekciju nego što njena ponavljanja opravdavaju: sajla od 50 kg posle 3 × 15
> sa RIR 4 je išla na 55 kg, a po Epley-u tih 15 ponavljanja sa RIR 1 ide na 53,3 (predlog je
> sada 52,5). Ista kriva sada važi za korekciju, procenu maksimuma, radnu težinu i korak.

Serija ispod donje granice opsega meri se kapacitetom: ponavljanja plus RIR, u odnosu na
donju granicu. 5 ponavljanja sa RIR 2 u opsegu 8–12 je isto što i otkaz na 7, pa sledeći put
težina pada. Zato isto odstupanje vredi isto u oba smera, a otkaz daleko ispod opsega stiže i
do granice od −10%. Naviše granicu dostižu samo nedelje sa malo ponavljanja i ciljnim RIR-om 1
(npr. 6–10 ili 3–5): RIR na ekranu ide do 5, a četiri poena iznad cilja su u 8–12 oko 9,8%.

Korak tega ograničava koliko fino korekcija može da se izrazi: do pet koraka težine (bučice
do 10 kg, šipka i sajla do 12,5 kg, mašina do 25 kg) čak i punih −10% zaokruživanje vraća na
istu težinu. Kad se to desi posle sesije koja je bila **ispod dna opsega** i bar **tri ponavljanja** teža
od ciljnog RIR-a — na primer 5, 4 i 4 sa RIR 1 u opsegu 8–12 — težina se spušta za **jedan
korak**, osim kad bi tako ostala prazna ruka (bučica od 2 kg nema lakšu). Manja razlika tu
ostavlja težinu (otkaz na 7, jedno ispod dna), pa se napreduje ponavljanjima. Sesija u opsegu
nikad ne spušta težinu za korak, ni kad je ciljna rezerva velika: 9 ponavljanja bez rezerve u
8–12 sa ciljem RIR 3 ostaje na istoj bučici.

**Procena maksimuma (e1RM).** Epley formula preko efektivnih ponavljanja
(`ponavljanja + RIR`), samo za serije do 12 ponavljanja **i sa RIR-om do 3**. Serija sa
većom rezervom ne daje procenu: 100 kg × 12 sa RIR 5 „čita" 157 kg tamo gde ista serija do
otkaza čita 140. Serije iz deload nedelje se namerno **ne** upisuju — submaksimalne su, pa
bi veštački oborile trend.

Granica od 12 važi za **odrađena** ponavljanja, ne za efektivna. Serija od 12 sa RIR 3 vredi 15
efektivnih i daje procenu: rezerva se dodaje kao ponavljanja koja serija nije uradila, a
granica od RIR 3 drži tu ekstrapolaciju kratkom. Granica na efektivnim ponavljanjima bi
odbila i seriju od 10 sa RIR 3, najobičniju seriju hipertrofije. **Jedno ponavljanje do
otkaza** je sam maksimum: 100 kg × 1 uz RIR 0 daje 100, a ne 103,3 koliko bi rekao Epley.

**Start novog bloka.** Uzima se **najbolja** procena iz poslednjih **56 dana**, ne poslednja
— poslednji zapis može biti sa lošeg dana. Dva izuzetka: ako najbolja stoji više od **5%**
iznad druge po redu, uzima se druga (to je jedna omašena procena, a ne napredak), i ako si u
tom prozoru **ručno** uneo maksimum, starije procene se ne računaju. Ako u prozoru nema
ničega, uzima se najnoviji zapis ikada, da se posle pauze ne krene od praznih opterećenja.
Taj broj opisuje tebe od pre pauze, pa ekran treninga navodi vežbe bloka koje još nisu
odrađene a polaze od takvog maksimuma, uz njegovu starost; ekran maksimuma piše starost uz
red. Za koliko je preteško sistem ne procenjuje, jer pad zavisi od dužine pauze i od
treniranosti: prvi trening sa tom vežbom odradi opreznije i spusti težinu ako treba. Posle
njega se opterećenje računa iz onoga što si digao, i vežba nestaje iz napomene. Nov unos ili
test-serija menja maksimum i preračunava opterećenja prve nedelje u treninzima koji još nisu
započeti (ni sa jednom upisanom serijom). Kasnije nedelje opterećenje dobijaju kad se isti dan
prethodne nedelje završi, ili se računaju pri otvaranju: iz najsvežijeg maksimuma, a posle preskočenog treninga istog propisa od
težine koja je za njega već bila upisana. Ako si u međuvremenu sam uneo maksimum ili test-seriju, važi nov podatak
(osim test-serije koju sistem još ne uzima jer je mnogo iznad ostalih).

**Automatski deload.** Iz svake završene nedelje se računa ocena umora iz pet signala:
odstupanje RIR-a, udeo serija do otkaza, pad procenjenog 1RM, volumen u odnosu na MRV i tvoj
odgovor na pitanje „Kako se osećaš posle treninga?" (vidi ispod). Nijedan signal sam ne može da
pokrene deload — najteži nosi 0,35 naspram praga 0,60, pa se bar dva moraju složiti, i to
**i u krajnjem slučaju**: nedelja u kojoj je baš svaka serija
išla do otkaza nosi taj jedan signal (0,25) i sama ne pokreće deload. Ne pokreće ga ni uz
potvrđen pad snage (0,50) ni uz volumen na MRV-u (0,40), nego tek uz oba (0,65). Kad se pokrene: serije prepolovljene, opterećenje 90%
stvarno korišćenog, ciljni RIR podignut za dva. Pokreće se najviše jednom po bloku.

Pad snage se računa tek kad ga potvrdi i **prethodna uporediva nedelja**, padom od bar 1%.
(Granice volumena sude drugačije: po proseku dve nedelje, uz prag od 2,5%.) Jedan slab dan spušta i rezervu i procenu maksimuma, pa bi „dva
signala se slažu" bila jedna loša nedelja izbrojana dvaput. Nedelja hipertrofije koja je pala
6% uz RIR jedan ispod cilja zato sama ne pokreće deload (0,35), a ista takva nedelja posle još
jednog pada ga pokreće (0,60). U ravnom bloku od četiri nedelje pad snage zato ne može da
povuče deload: druga nedelja nema potvrdu, a posle treće ionako sledi planirani deload. Otkazi i
rezerva i dalje mogu.

**Odgovor o umoru.** Uz „Završi trening" stoji jedno neobavezno pitanje: kako se osećaš, od 1 (sveže)
do 5 (iscrpljen). Ne čita se broj nego **porast**: koliko je prosek odgovora ove nedelje viši od proseka
tvojih ranijih nedelja u istom bloku (nedelje rasterećenja se ne broje, jer se u njima osećaš bolje), pa nema
„tačnog" odgovora, a ko uvek kaže 4 nema porast. Prva nedelja nema sa čim da se poredi. Porast od jednog
poena daje signalu punu težinu (0,20), ali samo kad je i **prethodna nedelja** porasla za bar pola
poena: jedan slab dan spušta snagu i rezervu a diže i odgovor, pa bi jedna loša nedelja bila izbrojana tri
puta. Težina je 0,20, a ne 0,25, jer bi uz rezervu (0,35) 0,25 dalo tačno prag 0,60 srednjeg nivoa — par koji
deli uzrok tamo ne sme sam da pokrene rasterećenje (0,55), treći signal mora da se pridruži. **Za naprednog je
prag 0,50**, pa tamo rezerva i potvrđen odgovor jesu dovoljni, kao što su to već bili rezerva i volumen na MRV-u
(0,50); potvrda (dve nedelje zaredom) je ono što taj par čini retkim, a simulacija daje cenu: lažno
rasterećenje kod naprednog koji napreduje na MAV-u 1,4% → 3,5%. Odgovor **sam, bez drugog signala**, nikad ne
pokreće deload. Početnik prag nema, pa njegov odgovor menja samo prikazanu ocenu. Ko ne odgovara dobija ocenu
kao i pre. Ocena zato sada može da pređe 1 (najviše 1,20).

U ravnom bloku od četiri nedelje odgovor, kao ni pad snage, ne može da povuče rasterećenje: druga nedelja nema
prethodnu koja bi je potvrdila, a posle treće ionako sledi planirano. U periodizovanom bloku od šest nedelja
simulacija (`docs/simulations/subjective_fatigue.py`) daje: lažno rasterećenje kod vežbača koji napreduje na
MRV-u 5-6% (bilo 2,7%), a stvaran pad od 3% nedeljno uhvaćen u oko 70% blokova (bilo 55%). **Pretpostavke
simulacije za odgovor nisu merene** (aplikacija ga do sada nije prikupljala): koliko odgovor prati stvaran umor
i koliko deli uzrok sa slabim danom su brojevi izabrani u rasponu, ne izmereni.

**Deload rasterećuje i napor.** Ciljni RIR deload nedelje je tvoj ciljni RIR **+2**
(hipertrofija 3, snaga 4; najviše 4, pa kod održavanja, čiji je ciljni RIR 3, deload nosi samo jedan više). Pad opterećenja od 10% po Epley-u vredi oko tri ponavljanja, pa
se isti opseg na 90% odrađuje sa više u rezervi: sa maksimumom od 130 kg deload je 90 kg, a
RIR 1 se na toj težini dostiže tek na dvanaestom ponavljanju — po naporu skoro normalna
radna serija. Opseg ponavljanja se ne dira, jer bi to promenilo i sam pokret.

**Ocena umora je pravilo ovog sistema, ne merenje.** Težine signala (RIR 0,35, otkazi 0,25,
pad snage 0,25, volumen 0,15, tvoj odgovor 0,20) i pragovi (0,60 za srednji nivo, 0,50 za napredni) ne potiču iz
literature: nijedno istraživanje ne daje formulu po kojoj se ovi signali sabiraju u odluku o
deload-u. Izabrani su tako da nijedan signal sam ne pokreće deload, a lažni deload-ovi i
propušteni padovi su izmereni simulacijom (`docs/simulations/fatigue_signal_noise.py`). Šum u
njoj je modelovan prema literaturi, ali deo je pretpostavka modela, ne izmeren podatak. Ako ti deload dolazi prerano ili prekasno, to je
podešavanje, a ne greška u tvom treningu.

Deload je lakši od težine iz koje je izveden kad god korak to dozvoljava. Kod lakog tega 90%
se zaokruži nazad na istu težinu (10 kg na koraku od 2 kg: 9 → 10), pa tada deload ide
**korak ispod** (8 kg). Težina od jednog koraka (bučica od 2 kg), teret lakši od koraka i sama
telesna masa nemaju lakše — tu deload rasterećuje serijama i rezervom. Napomene ispod unosa u
deload nedelji ćute: posle nje se nastavlja od težine zarađene pre nje.

**Sastav treninga.** Iz spiska vežbi u danu uzimaju se prvo složene (do broja koji tvoj nivo
dozvoljava), pa izolacione dok se ne popune mesta. Trening nikad nema manje od tri vežbe.
Vežbe su iste u svakom bloku, ali u bloku snage glavna dizanja idu na početak treninga, i pre složene vežbe koja je tu
pomoćni rad — kod Legs Specialization leg press ide pre bugarskog čučnja.

Ovo važi **samo za ugrađene šablone**. Lični šablon se ne prekraja: u trening ulaze tačno
tvoje vežbe, pa i dan sa jednom vežbom ostaje dan sa jednom vežbom.

**Glavna dizanja bloka snage stoje na propisu** — i kod ugrađenog i kod ličnog šablona.
Glavno dizanje je složena vežba u opsegu snage: kod ugrađenog šablona svaka koja ga podnosi,
kod ličnog svaka kojoj si dao opseg do 6 (leg press na 12–15 je u tvom bloku snage pomoćni rad,
a iskorak na 3–5 dizanje koje si izabrao da opteretiš). Balansiranje volumena ih ne pomera ni
naviše ni naniže zbog nedeljnog cilja: njihove serije su posao bloka, a volumen po mišiću se
podešava pomoćnim radom oko njih. Spustiti ih može samo granica oporavka — MRV nedelje ili
granica po treningu — i to tek kad pomoćni rad za isti mišić više nema šta da da; kad glavno
dizanje padne za celu seriju, mesto koje ostane vraća se pomoćnom radu.

**Mrtvo dizanje ima najviše 4 serije**, osim kad je glavno dizanje bloka snage. Zamara više nego što gradi, a balansiranje
ga je dizalo do 6, jer jedno puni četiri mišića. Ono što mu fali dobijaju vežbe koje isti mišić rade jeftinije. Broj koji si
sam upisao u svoj šablon ostaje. Kad njime zameniš drugu vežbu do kraja bloka, granica važi; kad ga uzmeš samo za jedan
trening, ostaje broj serija vežbe koju menja, pa stani ranije ako ih je više.

**Granica po treningu.** Predlog serija cilja nedelju, ali se nedelja odrađuje trening po
trening: jedan mišić u jednom treningu dobija najviše oko **11 serija** (sekundarni mišić broji
pola serije, kao i u nedeljnom volumenu). Preko toga dalje serije u istom treningu više ne
donose merljiv rast, a oporavak troše. Ako isti mišić trenira i neki drugi dan, višak se seli
tamo koliko taj trening može da primi; ostatak otpada, pa nedelja ostaje ispod cilja. Granica
se drži u istom prozoru kao i ostalo balansiranje — najviše dve serije od propisa i najviše šest
po vežbi (izolacija četiri u bloku snage, pet u ostalim) — pa trening čiji je propis mnogo veći ostaje iznad nje. Kod ugrađenih šablona takvog treninga više nema, a
kod ličnog sa mnogo serija za jedan mišić u danu ima. Kod izbora „Prati moj šablon"
balansiranje se ne pokreće, pa ni ova granica: serije tada menjaju samo raspored kroz nedelje
i deload.

**Periodizovane nedelje.** Kad se propis menja iz nedelje u nedelju (linearan i obrnut
model), opterećenje se ne prenosi kroz „+ jedan korak" nego se ponovo izvodi iz najsvežije
procene 1RM-a i propisa te nedelje. Nedelja koja pada sa 10 na 5 ponavljanja mora da bude
osetno teža, a ne ista uvećana za korak. Tako dobijena težina se
zaokružuje **naniže** na korak vežbe, kao i početna: iz maksimuma od 100 kg za jednu seriju od 8 uz RIR 1 izlazi 76,9 kg, pa
dobijaš 75, a ne 77,5. Uz više serija ide i **1% manje za svaku posle prve**, jer kasnije serije počinješ umoran: za četiri je
to 74,6 kg, dakle 72,5. Prva serija je zato malo lakša od cilja. Računaju se serije koje propisuje blok, a ne one koje doda
prilagođavanje volumenu. Važi i obrnuto: kad na toj težini i poslednju seriju odradiš po planu, aplikacija računa da ti je
maksimum za isto toliko veći od onog koji vidiš na ekranu. Zato ko serije odradi po planu ne kreće lakše u sledećem bloku, a iz
nedelje u nedelju težina pada samo kad propis traži više ponavljanja, veću rezervu ili više serija. Rekordi to ne uzimaju u
obzir. Ekran „Poznati maksimumi“ pokazuje zapis od koga plan polazi, sa procenom njegove najbolje serije. Posle treninga boljeg od
plana to ume da bude broj malo ispod maksimuma koji si ranije uneo, a da težine ipak porastu. Zaokruživanje naviše bi potrošilo rezervu pre prve serije, a laku bučicu bi diglo za
ceo korak koji nisi zaradio. Korak koji si zaradio na vrhu opsega ostaje, osim kad sledeća nedelja traži više ponavljanja ili veću
rezervu, i kad je opseg uzak (5×5). Težina koju si podigao a nije na mreži koraka (32,5 kg na mašini od 5) ostaje dok je
maksimum dozvoljava.

**Granica od 12 ponavljanja pomera opseg, ne sužava ga.** Nedelja koja bi propisala više od
12 ponavljanja se spusti nazad i **zadrži širinu** tvog opsega, a ponavljanja koja granica
pojede dobijaš kao **jednu seriju više**. Zato faza volumena hipertrofije stoji na 8–12 sa
šest serija složene vežbe (izolacija staje na pet), a ne na 11–12 sa pet — dupla progresija u opsegu od dva ponavljanja nema po
čemu da raste. Za opseg koji ide preko 12 (izolacija iz ličnog šablona, ili iz ranije napravljenog bloka) ta granica je 20. Donja granica od 3 ponavljanja je drugačija: ona sme da suzi opseg, jer ispod
tri ponavljanja blok više nije ono što piše da jeste.

---

## Česta pitanja i problemi

**Prijava otiskom ne radi.**
Dugme postoji samo ako pregledač to podržava i ako server zna svoju adresu. Ako piše „Prijava otiskom nije uspela",
prijavi se lozinkom; ako si menjao lozinku preko „Zaboravljena lozinka?", uređaj treba dodati ponovo. Ako zatvoriš
upit telefona, ništa se ne dešava.

**Piše „Čeka slanje" i ne odlazi.**
Proveri vezu, pa dodirni **„Pošalji sada"** u traci na vrhu. Ako je serija odbijena, piše razlog: **„Pokušaj
ponovo"** je šalje opet, a **„Odbaci"** je briše sa telefona (ono što server već ima ostaje).

**Nemam 1RM ni za jednu vežbu — mogu li da počnem?**
Da. Prva nedelja neće imati predložena opterećenja, na karticama će pisati *„unesi težinu po
osećaju"*. Od drugog treninga sistem računa sam.

**Zaboravio sam lozinku.**
Na ekranu za prijavu dodirni **„Zaboravljena lozinka?"**, upiši adresu i otvori link iz poruke (važi
1 sat). Nova lozinka odjavljuje sve uređaje, a na adresu stiže obaveštenje o promeni. Poruka se šalje
samo ako adresa ima nalog, a ekran to namerno ne otkriva. Ako linka na prijavi nema, server ne šalje
poštu i nalog se ne može povratiti.

**Promenio sam adresu, a poruka sa linkom ne stiže.**
Link ide na **novu** adresu: proveri i neželjenu poštu. Ako si zatražio promenu dvaput u razmaku kraćem od
2 minuta, server odbija drugi zahtev; prvi link ostaje važeći. Ako nova adresa već pripada drugom nalogu, poruka
neće stići, a ekran to namerno ne kaže. Link važi 24 sata; posle toga zatraži promenu iznova. Ako više ne
možeš da pročitaš ni staru ni novu adresu, a znaš lozinku, prijavljen si i možeš da zatražiš promenu na adresu
koju čitaš.

**„Previše pokušaja. Sačekaj … s, pa probaj ponovo."**
Registracija je ograničena na **5 pokušaja po satu** sa iste adrese, prijava, promena lozinke,
potvrda adrese, nova lozinka i potvrda nove adrese na **20 u minuti**, a zahtevi za poruku (link za lozinku,
ponovno slanje potvrde i promena adrese) na **5 u 15 minuta**. Sačekaj koliko poruka kaže i pokušaj ponovo.

**Prijava stalno kaže „Pogrešan email ili lozinka“, a lozinka je ispravna.**
Posle **pet pogrešnih lozinki** za isti nalog sa iste mrežne adrese ta adresa je **pet minuta** odbijena za taj nalog, i
ispravna lozinka se tada odbija istom porukom. Sa druge mreže (na primer mobilni podaci umesto Wi-Fi-ja) prijava radi
odmah, a tuđi pokušaji pogađanja tvog naloga tebe sa tvoje mreže ne zaključavaju. Ako si zaboravio lozinku, koristi
„Zaboravljena lozinka?“ na ekranu za prijavu.

**Uneo sam pogrešnu seriju.**
Dok trening traje — olovka za izmenu, kanta za brisanje. Kad je trening završen, otvori ga i
klikni **„Ispravi trening"** (vidi „Ispravka završenog treninga" u koraku 5). To radi dok sledeći
trening istog dana nije počeo; posle toga se serije ne menjaju.

**Preskočio sam trening iz sredine nedelje.**
Treninzi se ne moraju raditi redom i sistem ne prepisuje ciljeve već odrađenim treninzima;
datum je predlog, ne rok. Ali ako trening **nećeš** odraditi, reci to: otvori ga i klikni
**„Preskoči ovaj trening"**.

Razlog je što nedelja čeka svaki svoj trening. Dok ga čeka, ne ocenjuje se za umor (pa nema
ni auto-deload-a), njen volumen ne uči granice, i — ako je to poslednji nedovršen trening
bloka — **sledeći blok plana se ne generiše**. Preskakanje je odgovor: nedelja se zatvara i
plan ide dalje.

Ništa se ne briše. Propis, opseg i opterećenja ostaju zapisani, a **„Vrati na plan"** vraća
trening među planirane. Preskočiti se može samo trening koji nije započet.

Dve posledice koje treba da znaš:

- Nedelja sa preskočenim danom **ne uči granice volumena**. Uradila je manje nego što je
  propisala, pa o tome koliko ti volumena treba ne govori ništa.
- Kada posle toga završiš neki trening iz iste nedelje, balansiranje volumena deo
  preskočenog rada prebaci na dane koji ostaju (osim kad blok prati tvoj šablon). Izmereno: dan sa 24 serije je posle
  preskočenog drugog dana za noge dobio 30. Ako to ne želiš, smanji serije ručno.

**Na Push/Pull/Legs mišići stoje ispod cilja.**
Tako i treba da izgleda. Taj šablon svaki mišić trenira jednom nedeljno, pa ceo nedeljni
volumen jednog mišića pada u jedan trening, a u jednom treningu korisno staje oko 11 serija
(vidi „Granica po treningu"). Izmereno na srednjem nivou, ravan blok:

| Mišić | Nedeljno, bez granice → sa granicom | Cilj |
|---|---|---|
| grudi | 16 → 11 | 16 |
| latovi | 6 → 6 | 9 |
| gornja leđa | 9,5 → 9,5 | 9 |
| bočni deltoid | 13 → 13 | 16 |
| zadnji deltoid | 5 → 5 | 8 |
| kvadriceps | 11 → 11 | 14 |
| biceps | 10 → 10 | 14 |
| triceps | 11 → 10 | 12 |

Granica ovde seče grudi i, za jednu seriju, triceps; leđa su na ceni koju propis daje, jer Pull dan srednjem nivou daje po
jedno veslanje i jedan zgib, a latovi tako nemaju dve vežbe. Kod početnika je Barbell Curl druga izolacija
Pull dana, pa biceps ni u jednoj nedelji ne pada ispod minimuma (MEV 6); u nedeljama volumena
granica ga u hipertrofiji spušta sa 14 na 11. Cena je trbuh: Cable Crunch je ustupio mesto drugom bočnom
podizanju, pa početnik na ovom šablonu nema vežbu za trbuh. Za više volumena uzmi
šablon koji mišić trenira dva puta nedeljno (Upper/Lower, Full Body, Push/Pull/Legs x2).

**Promenio sam nivo iskustva usred bloka.**
Tekući blok ostaje nepromenjen — namerno, da se plan u toku ne bi prekrajao ispod ruku.
Novi nivo važi za sledeći generisani blok.

**Napravio sam lični šablon, a plan ne pokazuje broj serija koji sam uneo.**
Ako blok **prati tvoj šablon**, u linearnom i obrnutom rasporedu tvoji brojevi stoje u **trećoj** nedelji, a ostale se
pomeraju od nje; u ravnom stoje u svakoj trenažnoj. Ako je na „Prilagodi ciljnom volumenu", što važi i za starije planove,
broj serija se razlikuje i tamo. Nivo iskustva ovde **ne** menja broj serija — kod ličnog šablona polazi se od tvog unosa, ne od nivoa.

Uz lični šablon čarobnjak predlaže **Broj serija → Prati moj šablon**: serije polaze od tvog unosa i menjaju se samo po
izabranom rasporedu i deload-u. Sistem ih ne ispravlja ni ka cilju ni ispod granice oporavka (MRV), pa nedelja može da
ostane ispod cilja ili da je pređe. Ako hoćeš da sistem podešava serije ka cilju volumena, u bloku izaberi **Prilagodi
ciljnom volumenu**; tada je tvoj broj sidro oko koga se predlog pomera. To vredi izabrati i za kopiju ugrađenog šablona u
linearnom ili obrnutom rasporedu, jer njene serije nisu tvoja namera, a doslovno praćene u nekim nedeljama prelaze MRV. Tako se predlaže i za **održavanje**, jer se
ono na minimalni volumen spušta samo prilagođavanjem. Izbor se nudi samo uz lični šablon, i ne menja planove koji već postoje.
Ugrađeni šabloni nose raspored vežbi, a ne nameru o volumenu, i u periodizovanom bloku bi
doslovno propisivali nedelje iznad MRV-a, pa se uvek prilagođavaju ciljnom volumenu.

**Ne mogu da obrišem lični šablon.**
Koristi ga blok tekućeg plana koji još nije generisan. Obriši taj plan ili sačekaj da
blok bude napravljen, pa će brisanje proći.

**Volumen mi je stalno „iznad" za neku grupu.**
Znači da prelaziš svoj MRV. Granice se same spuštaju posle završenih nedelja, ali možeš i
odmah da uzmeš šablon sa manje preklapanja ili da smanjiš broj serija.

**Volumen mi je „ispod" iako radim mnogo serija.**
Verovatno su serije predaleko od otkaza. Sa RIR 5+ serija ne ulazi u volumen uopšte, sa
RIR 4 ulazi upola. Ili idi bliže otkazu, ili dodaj serije.

**Blok na ekranu „Plan" piše da čeka, a prethodni je gotov.**
Otvori ekran „Plan" — sistem pri čitanju sam popravlja plan koji je ostao bez tekućeg
bloka i generiše sledeći.

---

## Šta aplikacija ne radi

Namerno je van opsega, da ne bi bilo iznenađenja:

- pošta služi za potvrdu adrese, novu lozinku i promenu adrese; bez nje se adresa ne može promeniti;
- nema više jezika (interfejs je samo na srpskom);
- nema potpunog offline režima: serije unete bez veze čekaju na telefonu i šalju se kasnije, ali aplikacija bez veze ne
  može da se otvori, a sve ostalo (planovi, završavanje treninga, statistika) traži server;
- **ne može se promeniti periodizacija već generisanog bloka** — pravi se novi;
- nema deljenja plana, trenera ni više korisnika na jednom nalogu;
