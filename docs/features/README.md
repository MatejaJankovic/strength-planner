# Šta je urađeno, po granama

Beleške za pregled, ne formalan tekst. Svaka strana ima isti raspored: **problem** (šta je
aplikacija radila i zašto to nije bilo dobro), **rešenje**, **provera** i **poznata
ograničenja** — uključujući ono što je revizija koda našla i kako je ispravljeno.

U tabelama krugova, red bez linka znači da beleške nema (obrisana je, ili je PR menjao samo dokumente): opisivala je samo izmenu
teksta, stila, uputstva ili navigacije, ili pravilo koje je kasnije zamenjeno. Ostaje u git
istoriji.

## Prvi krug — „future improvements" iz prvobitnog plana

| Grana | O čemu je | PR |
|---|---|---|
| [Korak opterećenja po vežbi](per-exercise-weight-step.md) | Šipka i bučice ne idu istim koracima; korak se izvodi iz sprave, uz mogućnost ručne izmene | #2 |
| [Serije do otkaza](failed-reps-logging.md) | Zastavica otkaza i broj urađenih ponavljanja, uz simetričnu korekciju opterećenja | #3 → #7 |
| [Adaptivne MEV/MRV granice](adaptive-volume-landmarks.md) | Granice volumena se uče iz odgovora korisnika umesto da stoje na populacionom proseku | #4 |
| [Automatski deload](auto-deload.md) | Rasterećenje se pokreće iz izmerenog zamora, a ne iz kalendara | #5 |
| [Makrociklusi](macrocycles.md) | Lanac blokova; sledeći se generiše kad prethodni završi, od 1RM vrednosti koje tada važe | #6 |

## Drugi krug — izvedeno iz priručnika

Analiza sa ishodom po stavci: [`../analiza-prirucnika.md`](../analiza-prirucnika.md).

| Grana | O čemu je | PR |
|---|---|---|
| [Stimulativni volumen i MAV](stimulative-volume.md) | Serija daleko od otkaza se ne broji isto; dodat MAV kao ciljna vrednost | #8 |
| [Nivo iskustva određuje program](experience-level.md) | Nivo iz profila konačno utiče na plan — četiri poluge umesto nijedne | #9 |
| [Više šablona](more-templates.md) | Sedam šablona za 2–6 dana nedeljno, plus izolacione vežbe kojih uopšte nije bilo | #10 |
| [Periodizacija po nedeljama](periodization-models.md) | Nedelje unutar bloka više nisu iste: ravan, linearan i obrnut raspored | #11 |

## Peti krug — predlog serija koji cilja volumen

| Grana | O čemu je | PR |
|---|---|---|
| [Predlog serija po nedeljnom volumenu](weekly-volume-set-targets.md) | Broj serija se bira tako da nedelja padne u ciljnu zonu svakog mišića, i prilagođava se kada trening ne ispuni predlog | #37 |

## Šesti krug — ispravke po spisku korisnika

| Grana | O čemu je | PR |
|---|---|---|
| [Raspored na telefonu i tekst](mobile-layout-and-copy.md) | Navigacija u dva reda, izbor nedelje prelomljen, naslov plana preko pola ekrana, meniji bloka nečitljivi; plus izmene teksta i uklanjanje dugih crta | #39 |
| [Polja profila](profile-fields.md) | Pol je bio slobodan tekst pa se izabrana vrednost nije prikazivala; sada je enum. Uklonjeno "Treninga nedeljno", koje je služilo samo oznaci "predlog za tebe" | #40 → #42 |
| [Lični šabloni treninga](custom-workout-templates.md) | Sam biraš dane, vežbe, serije i opseg ponavljanja; auto-regulacija nastavlja da radi nad tvojim brojevima | #41 |

## Sedmi krug — kretanje kroz aplikaciju

| Grana | O čemu je | PR |
|---|---|---|
| Red sa serijama i ponavljanjima | Oznaka "Ponavljanja od" se prelamala, pa su tri polja stajala na dve visine | #44 |
| Šabloni u profilu | "Moji šabloni" se otvaraju iz profila, a ne iz čarobnjaka za mezociklus | #45 |
| [Trening samo kroz plan](macrocycle-first.md) | Jedan ulaz umesto dva; brisanje na nivou plana, čime prestaje da se vraća obrisano | #46 |
| [Pregled bloka](macrocycle-block-preview.md) | Klik na blok pokazuje šta nosi - propis ako je generisan, šablon ako čeka red | #47 |

## Osmi krug — registracija i profil

Redom, svaka grana spojena pre sledeće. Detalji o odlukama su u CLAUDE.md.

| Grana | O čemu je | PR |
|---|---|---|
| [Registracija kao čarobnjak](registration-wizard.md) | Osam ekrana, po jedno pitanje; nalog nastaje posle poslednjeg pitanja, jednim zahtevom; dodata visina | #49 |
| [Ime, slika i izmena profila](profile-identity.md) | Ime i slika na profilu, sve izmene na `/profile/edit`; tip slike se određuje iz bajtova | #50 |
| [Profil kao raskrsnica](profile-dashboard.md) | Profil je pregled sa dashboard-om; podešavanja, vežbe, brisanje naloga | #51 |

Pre revizije logike treninga spojene su još tri grane, koje ni jedan krug ne obuhvata:

| Grana | O čemu je | PR |
|---|---|---|
| [Ko odlučuje o broju serija](set-allocation-choice.md) | Blok sam bira da li se brojevi iz šablona čuvaju ili balansiraju | #56 |
| [Otkaz iz brojeva](effective-rir-below-range.md) | Serija ispod opsega sa nula u rezervi je otkaz i bez kvačice | #58 |
| [Šabloni za noge sa dokazima](evidence-based-leg-templates.md) | Šest novih vežbi, dva šablona i zašto ne bro split | #59 |

## Deveti krug — logika progresije opterećenja

Pregled logike treninga (odeljak A: sve što direktno menja predloženu težinu).

| Grana | O čemu je | PR |
|---|---|---|
| [Vrh opsega više ne spušta težinu](load-progression-top-of-range.md) | Korekcija po RIR-u je poništavala korak na vrhu opsega, a iznad 125 kg obarala težinu; serija ispod opsega sa rezervom je dizala težinu | #60 |
| [Radna težina i rezime](progression-reference-and-summary.md) | Progresija je polazila od proseka težina, vežba bez serija je nosila punu težinu u deload, a strelica u rezimeu nije govorila o prikazanom broju | #61 |
| [Pouzdanost procene maksimuma](e1rm-reliability.md) | Serija daleko od otkaza je davala e1RM, a jedna naduvana procena je osam nedelja bila polazna težina bloka | #62 |
| [Sopstvena masa je opterećenje](bodyweight-load.md) | Zgib se vodio kao 0 kg, pa je e1RM bio nula, tonaža nula, a progresija je nudila korak više (1 kg) na vežbi koja se ne opterećuje | #63 |

## Deseti krug — periodizacija, deload, volumen

Isti pregled logike treninga, odeljak B: sve što odlučuje o propisu nedelje — raspored kroz
blok, rasterecenje i cilj volumena.

| Grana | O čemu je | PR |
|---|---|---|
| [Prozor ponavljanja i fiksan broj](rep-window-and-fixed-reps.md) | Faza volumena hipertrofije je ispadala kao opseg od dva ponavljanja (11–12), a lični šablon sa 5–5 je u planu dobijao 5–6 | #65 |
| [Deload rasterećuje i napor](deload-intensity.md) | Deload je spuštao opterećenje na 90% ali držao ciljni RIR, pa je po naporu bio normalna radna serija | #66 |
| Izolacija ne ide na opseg snage | Blok snage je propisivao 3–6 (u petoj nedelji 3–4) i za bočno podizanje, letenje i pregibe — pet od šest vežbi naprednog vežbača; pravilo je zamenio [opseg po ulozi vežbe](rep-ranges-by-role.md) (#91) | #67 |
| [Cilj volumena prati nedelju](weekly-volume-target.md) | Balansiranje je svaku nedelju gadjalo u MAV, pa je talas serija iz periodizacije nestajao (24, 24, 16, 16, 12 → 16 svake nedelje); blok snage je gadjao hipertrofijski MAV | #68 |

## Jedanaesti krug — učenje granica i ocena umora

Isti pregled logike treninga, odeljak C: kako se signali čitaju — šta nosi umor, a šta
granice volumena.

| Grana | O čemu je | PR |
|---|---|---|
| [Nezavisni signali umora](independent-fatigue-signals.md) | Nedelja u kojoj je sve išlo do otkaza je istom činjenicom punila dva od četiri signala i sama pokretala deload; granice volumena su imale drugu definiciju iste mere | #70 |
| [Pad snage poredivim sa poredivim](comparable-strength-change.md) | Nedelja odrađena na vrhu opsega pa nedelja na dnu — obe po propisu — čitala se kao pad snage od 7.2% u ravnom bloku | #71 |
| [Granice uče iz snage](volume-limits-learn-from-strength.md) | MEV i MAV su se pomerali po osećaju serija (RIR), što progresija već ispravlja opterećenjem — jedan uzrok je dizao i cilj i težinu; pravilo za MEV je bilo obrnuto | #72 |

## Dvanaesti krug — kod i uputstvo da govore isto

Isti pregled logike treninga, odeljak D: mesta na kojima aplikacija radi jedno, a uputstvo
tvrdi drugo.

| Grana | O čemu je | PR |
|---|---|---|
| [Nivo pripada bloku](level-locked-to-block.md) | Promena nivoa iskustva usred bloka je pomerala nedeljni cilj za grudi sa 16 na 19 serija i prag deload-a sa 0.60 na 0.50 — u planu koji je već propisan | #74 |
| [Preskočen trening](skip-workout.md) | Jedan trening koji vežbač nikada neće odraditi držao je nedelju otvorenom zauvek: bez ocene umora, bez učenja granica, i bez sledećeg bloka plana | #75 |
| [Ciljevi na kartici vežbe](workout-card-targets.md) | „Nema 1RM za ovu vežbu" je pisalo i kad maksimum postoji — 3 068 planova u razvojnoj bazi; ciljni broj ponavljanja se računao i nigde nije prikazivan | #76 |
| [Test-serija i brisanje maksimuma](one-rep-max-entry.md) | Unos test-serije iz koje sistem procenjuje maksimum bio je zamišljen — ekran ga nije imao; zapis se nije mogao obrisati | #77 |
| [Uslovi pri pravljenju plana](plan-creation-preconditions.md) | Nov plan je bez reči gasio tekući, a vežba bez maksimuma je tiho čekala da je vežbač unese po osećaju — oba treba reći | #78 |
| Uputstvo koje je ostalo iza koda | „Sedam ugrađenih" šablona kojih ima devet, tonaža koja „pokazuje da blok raste" a u periodizovanom bloku pada po planu, i dva značenja reči „podrazumevan" | #79 |

## Trinaesti krug — model vežbi

Isti pregled logike treninga, odeljak E: koji mišić koja vežba zaista radi, gde vežba stoji
u šablonu, i šta ekran prećutkuje o unosu.

| Grana | O čemu je | PR |
|---|---|---|
| [Doprinosi mišićima](muscle-contributions.md) | Potisak je punio budžet ramena a čučanj budžet zadnje lože, pa je balansiranje skidalo serije sa vežbi koje te mišiće jedine grade | #81 |
| [Raspored vežbi u šablonu](template-placement.md) | Jedina izolacija za leđa u jednom šablonu stajala je na danu za noge; u drugom je vežba za gornje telo tamo nužna, i merenje to pokazuje | #82 |
| [Napomene uz polje za težinu](load-input-notes.md) | Nigde nije pisalo da se kod bučica unosi jedna, iako je korak od 2 kg to i značio; a 0 kg na vežbi koja se opterećuje tiho je isključivalo vežbu iz svih računica | #83 |

## Četrnaesti krug — nauka o treningu

Revizija periodizacije, vežbi i napretka naspram priručnika i novije literature
(odeljak F). Prve tvrdnje o progresiji su testirane samo na težinama šipke; ovaj krug gleda i
ono što je ispod 20 kg, ono što blok radi kroz nedelje i ono što se tvrdi o volumenu.

| Grana | O čemu je | PR |
|---|---|---|
| [Korak mora da stane u opseg](load-step-absorption.md) | Bučica 8 → 10 kg (+25%) posle 3 × 12 ostavljala je 3–4 ponavljanja u opsegu 8–12; korekcija i deload lakih tegova su se zaokruživali nazad na istu težinu | #85 |
| [Slične vežbe ne idu u uzastopne dane](session-spacing.md) | Legs Specialization je stavljao noge tri dana zaredom, a Full Body (4 dana) čučanj pa RDL i leg press pa front squat u uzastopne dane | #86 |
| [Granica serija po treningu](session-volume-ceiling.md) | Balansiranje je gledalo samo nedelju, pa je Push dan Push/Pull/Legs nosio 16–18 serija za grudi; sada jedan mišić dobija najviše ~11 u jednom treningu (Remmert i sar. 2025, preprint) | #87 |
| Tekst na ekranu | Upozorenje na 0 kg je pominjalo praznu šipku i uz sajlu i bučice (ispravka iz runde 13 nije stigla u kod); sedam tekstova (čarobnjak plana, registracija) bilo je bez dijakritika | #88 |
| [Sastav bloka snage](strength-block-composition.md) | Napredni je i u bloku snage dobijao jednu složenu vežbu po treningu, iskoraci su nosili 3–6, a balansiranje je seklo bench pre razvlačenja (373 puta) | #89 |
| [Linearan model po priručniku](periodization-shapes.md) | Linearan model je spuštao serije kroz blok, pa je hipertrofija gađala MRV u dve najsvežije nedelje; predlog „obrnut za hipertrofiju" nije imao oslonac. Sada se za svaki blok predlaže linearan, a umor povlači deload najviše jednom po bloku | #90 |
| [Opseg po ulozi vežbe](rep-ranges-by-role.md) | Izolacije su nosile 8–12 u oba bloka, pa laka bučica nije mogla da primi korak; sada 10–20, uz poređenje snage na istoj težini iznad 12 ponavljanja | #91 |
| [Volumen naprednog nivoa](experience-volume-consistency.md) | Napredni je imao najviše granice volumena (×1.2) i najmanje serija (3), pa je propis bio ispod MEV-a u 153 od 240 nedelja-mišića i balansiranje ga je krpilo; sada kreće sa 4 | #92 |
| [Deload početnika](beginner-deload.md) | Ravan blok početnika je četvrtinu vremena provodio u rasterećenju, iako priručnik kaže da početnici o deload-u ne treba da razmišljaju; sada je i četvrta nedelja trenažna | #93 |
| [Šum u signalu snage](landmark-signal-noise.md) | Jedno nedeljno čitanje snage je pretežno šum, pa su MAV i MRV vežbača koji napreduje klizili naniže; snaga se sada sudi po proseku dve uzastopne nedelje (prag 2.5%, posle review-a #94) | #94, #97 |

## Petnaesti krug — revizija posle runde 14

Nalazi G1–G5 iz pregleda posle runde 14. Odluke: G1 se radi, G2 se prvo meri (pa je urađen),
G3 i G4 samo kao komentar i uputstvo, G5 (pauze između serija) ostaje van opsega. Nalaz G6 (signal volumena meren od
propisa) je napravljen pa odbačen merenjem; obrazloženje je na kraju
[beleške o šumu u signalu umora](fatigue-signal-noise.md).

| Grana | O čemu je | PR |
|---|---|---|
| [Korekcija po RIR-u čita Epley krivu](rir-correction-from-epley.md) | Korekcija je bila ravnih 3% po poenu za svaki propis, pa je laka izolacija dobijala oko 40% veću korekciju nego što njena ponavljanja opravdavaju (sajla 50 kg → 55 umesto 52.5) | #95 |
| [Pad snage u oceni umora traži dve nedelje](fatigue-signal-noise.md) | Jedan slab dan je punio i RIR i pad snage, pa je vežbač koji napreduje dobijao lažan deload u 12.5% periodizovanih blokova (na MRV-u u više od polovine); sada 0.3% i 3%, uz cenu da u ravnom bloku pad snage više ne povlači deload | #95 |
| [Šta je procena, a šta merenje](evidence-notes.md) | Stepenica stimulativnog volumena (RIR 4 upola, RIR 5 ništa) i granice MEV/MAV/MRV su procene iz priručnika, a ne izmerene vrednosti; komentar i uputstvo to sada kažu, pravila ostaju | #95 |

## Šesnaesti krug — zatvaranje revizije iz runde 14

Ostatak nalaza iz odeljka F (F8, F13, F15–F19) i jedan nov nalaz tokom rada („Prati moj šablon"
uz ugrađeni šablon). Svaka grana sa izmenom koda ima merenje vraćanjem, a svaka proveru uživo na
375 px. Dopuna #94 (#97) stoji u tabeli četrnaestog kruga.

| Grana | O čemu je | PR |
|---|---|---|
| [Ivice procene maksimuma](estimate-edges.md) | Test-serija 100 × 1 do otkaza je davala 103.3 kg; granica od 12 ponavljanja nije bila obrazložena kao izbor | #98 |
| [Star maksimum](stale-maximum-notice.md) | Blok je tiho polazio od maksimuma starijeg od 56 dana; sada ekran kaže koliko je star | #99 |
| [Doprinosi mišića, drugi deo](muscle-contributions-2.md) | Mrtvo dizanje je punilo leđa umesto gluteusa, a Hip Thrust zadnju ložu; udeo veslanja u ramenima je odbačen jer je sekao bočno podizanje | #100 |
| [„Prati moj šablon" samo za lični šablon](allocation-follow-template.md) | Uz ugrađeni šablon je propisivao nedelje iznad MRV-a, a ekran je govorio samo „može ostati ispod cilja" | #101 |
| Zatvaranje runde 14 | „Ispod MEV-a nema stimulusa" na ekranu; ocena umora nije bila nazvana heuristikom | #102 |
| Uputstvo i komentari, drugi prolaz | Četiri rečenice uputstva i dva komentara u kodu više nisu opisivali aplikaciju; Remmert i sar. nije bio označen kao preprint | #103 |
| [Test-harness za servise](service-harness.md) | Pravilo u servisu (#74, #99, #101) moglo je da se vrati uz ceo paket zelen; sada ga hvataju testovi nad servisom, osim dva pozivaoca iz #74 | #104 |
| [Leđa naprednog u bloku snage na Full Body](full-body-strength-back.md) | Leđa 11 naspram MEV-a 12 u lakšim nedeljama; Face Pull umesto Rear Delt Fly ih diže na 12.5 bez nove rupe, a biceps (9.5 naspram 10) je zakucan testom | #105 |
| [Nov maksimum preračunava prvu nedelju](recompute-pending-targets.md) | Test-serija posle pauze je sklanjala napomenu, a ne i opterećenje prve nedelje, jer je ono upisano pri generisanju | #106 |
| Stilovi ekrana treninga | `workout-session.scss` je bio na 7.93 od tvrdih 8 kB; spojeni ponovljeni blokovi, 7.48 kB; jedina promena izgleda je beleška ispod unosa (0.8 → 0.82 rem) | #107 |
| [Pravilo koraka: jedna tabela za server i ekran](step-absorption-shared-cases.md) | Kartica je na težini van mreže koraka tražila više ponavljanja nego što progresija traži (9 kg: 16 umesto 12); kopiju pravila na ekranu sada drži zajednička tabela od 5066 slučajeva i test nad samom progresijom | #108 |
| [Rame po glavama](shoulder-heads.md) | Zbirno „Shoulders" je krilo da bočni deltoid dobija 6–9 serija; sada tri glave sa RP granicama (MEV prednjeg i zadnjeg nula), drugo bočno podizanje u sedam šablona, bočni ispod MEV-a 486 → 70 parova | #109 |
| [Kalibraciona serija](calibration-set.md) | Svaka procena maksimuma počivala je na proceni rezerve; sada u poslednjoj trenažnoj nedelji prva serija prve vežbe ide do otkaza (srednji i napredni nivo, gde se serija može očitati), a granice volumena taj otkaz ne čitaju kao umor | #110 |
| [Zamena vežbe za ostatak bloka](exercise-substitution.md) | Generisan blok nije mogao da promeni vežbu; sada se menja u svakom treningu istog dana koji čeka, samo vežbom kojoj bi blok propisao isto (isti mišić, tip i opseg) | #111 |
| [Varijante u izduženom položaju](lengthened-variants.md) | Šabloni su koristili ležeći pregib nogu, iako je sedeći uz isti volumen dao veći rast (Maeo 2021); sada je sedeći u svim šablonima, a Incline Dumbbell Curl je u katalogu za zamenu i lične šablone | #112 |

## Osamnaesti krug — istorija koja može da se ispravi i pregleda

Plan runda 18–20: [`../plan-runde-18-20.md`](../plan-runde-18-20.md). Svaka grana je spojena pre nego što je sledeća
počela.

| Grana | O čemu je | PR |
|---|---|---|
| [Završetak treninga, podeljen na korake](session-completion-steps.md) | Preduslov za ispravku: metoda od 350 linija koju nijedan test nije pozivao, razdvojena bez promene ponašanja | #117 |
| [Ispravka završenog treninga](edit-completed-session.md) | Pogrešna serija je značila brisanje plana; sada se ispravlja dok ništa nije izgrađeno na njoj, a stari treninzi samo kao istorija | #118 |
| [Istorija treninga](training-history.md) | Jedno mesto koje nabraja šta je stvarno odrađeno kroz sve planove i blokove | #119 |
| [Analitika kroz sve blokove](full-history-analytics.md) | Tonaža i serije po kalendarskoj nedelji, sa granicama blokova | #120 |

## Devetnaesti krug — aplikacija na telefonu u teretani

| Grana | O čemu je | PR |
|---|---|---|
| [Lokalni HTTPS za telefon](local-https.md) | Wake Lock i instalacija traže bezbedan kontekst, a adresa računara u mreži to nije; CA van repozitorijuma, proksi umesto TLS-a na API-ju | #121 |
| [Instalacija i ekran koji se ne gasi](installable-app.md) | Manifest, ikone, Wake Lock koji se otpušta posle 15 minuta bez dodira; bez service worker-a | #122 |
| [Pomagala na treningu](workout-aids.md) | Tajmer pauze, ploče za šipku i zagrevanje, računato na klijentu | #123 |
| [Beleške uz trening i uz vežbu](workout-notes.md) | Podešavanje sprave i napomene imaju gde da se upišu; beleška vežbe pripada vežbi, ne planu | #124 |
| [Tamna tema](dark-theme.md) | Sve boje iz tokena po ulozi; svetla tema izmerena nepromenjena; u produkcionom buildu iza CSP-a nije radila dok pregled nije našao uzrok | #125 |

## Dvadeseti krug — model treninga

| Grana | O čemu je | PR |
|---|---|---|
| [Izmena bloka koji teče](edit-running-block.md) | Dodavanje i uklanjanje vežbe; propis vežbe je jedna funkcija za generator i za dodavanje | #126 |
| [Odgovor o umoru](subjective-fatigue.md) | Peti signal ocene umora, uz potvrdu iz prethodne nedelje; simulacija pre gradnje | #127 |
| [Leđa po glavama](back-heads.md) | Latovi i gornja leđa umesto jedne grupe; naučene granice se prevode, ne kopiraju | #128 |
| [Održavanje kao treći cilj](maintenance-goal.md) | Volumen oko MEV-a, težine se drže, granice se ne uče; svako pravilo koje čita cilj provereno sa trećom vrednošću | #129 |

## Pred objavljivanje

| Grana | O čemu je | PR |
|---|---|---|
| [Dve sitne ispravke iz starijih rundi](small-leftovers.md) | Završava se samo trening u toku; engleski naslovi grešaka na ekranu | #131 |
| [Zaključavanje prijave po paru (nalog, adresa)](lockout-per-address.md) | Pet pogrešnih lozinki odbija adresu s koje dolaze, a ne celi nalog: ko zna tuđu adresu više ne može da zaključa vlasnika | #162 |
| [Odjava prekida zahteve u toku](logout-inflight-requests.md) | Odgovor koji stigne posle odjave više ne puni keš podacima prethodnog naloga | #158 |
| [Plan i šabloni pod zaključavanjem naloga](account-lock-plans-and-templates.md) | Pravljenje plana, brisanje ličnog šablona, granica od dvadeset i brisanje plana čekaju jedno na drugo | #159 |
| [Isporuka na serveru](compose-production-readiness.md) | Port mimo HTTPS-a, restart, rotacija zapisa, otpremanje i prikaz slike profila iza nginx-a | #133 |
| [CI i zavisnosti](ci-and-dependencies.md) | Angular 22.3, bez `overrides` bloka, noviji akcijski koraci i izuzeci za lozinke iz testova | #134 |
| [Rezervne kopije](database-backup.md) | Noćna šifrovana kopija van servera, nedeljna proba vraćanja, oporavak jednom naredbom | #136 |
| [Prijava koja traje](refresh-sessions.md) | Token za obnavljanje u bazi, 30 dana; istek više ne izbacuje usred treninga. Rok je zamenila [odjava posle 1 sata](idle-sign-out.md) (#174) | #135 |
| [Privatnost i fontovi](privacy-and-local-fonts.md) | Politika privatnosti, pristanak pri registraciji, od 16 godina; fontovi sa sopstvenog servera | #137 |
| [Pošta za nalog](account-mail.md) | Potvrda email adrese i zaboravljena lozinka preko SMTP-a; bez pošte sve radi kao ranije | #138 |
| [Zapisi i manifest](production-logging-and-manifest.md) | SQL naredbe se u isporuci ne beleže; manifest ima ispravan tip; CI proverava web sliku | #139 |
| [Slika profila bez metapodataka](strip-photo-metadata.md) | Mesto, vreme i uređaj se uklanjaju pre čuvanja; orijentacija, boje i providnost ostaju | #140 |
| [Izvoz podataka](data-export.md) | Korisnik u Podešavanjima preuzima podatke koje baza čuva uz njegov nalog | #141 |
| [Provera veza pri vraćanju](restore-connection-check.md) | Vraćanje baze više ne odbija rad zbog kratkih internih veza | #142 |
| [PostgreSQL 18](postgres-18.md) | Isporuka na istoj verziji baze kao razvoj, uz uputstvo za prenos sa 16 | #143 |
| [Izmena ličnog šablona](custom-template-edit.md) | Čuvanje izmenjenog šablona više ne vraća grešku servera | #144 |
| [Dve neobračunate nedelje](volume-limits-two-weeks.md) | Završetak treninga više ne pada kada granice volumena obračunavaju dve nedelje odjednom | #145 |
| [Istovremeni obračuni](concurrent-week-close.md) | Završavanje, preskakanje i ispravka treninga istog naloga čekaju jedno na drugo | #146 |
| [Istovremeno čuvanje šablona](template-concurrent-save.md) | Sukob dva zahteva nad istim šablonom je poruka korisniku, a ne greška servera | #147 |
| [Zapisi o odbijanjima](expected-refusal-logging.md) | Očekivano odbijanje je jedan red u zapisima, a ne neobrađena greška | #148 |
| [.NET 10 i nginx 1.30](dotnet-10.md) | Prelazak na aktuelno izdanje sa dugoročnom podrškom pre objavljivanja | #150 |
| [Pošta spremna za pravi servis](mail-provider-readiness.md) | Resend i Brevo pregledani (izabran je Scaleway); dnevna granica i lokacija podataka iz podešavanja, probna poruka, SMTP kodovi u zapisima | #154 |
| [Politika prati rezervne kopije](privacy-follows-backups.md) | Kopije se pominju samo na serveru koji ih pravi | #155 |
| [Izgled poruka o nalogu](html-account-mail.md) | HTML poruke prilagođene Gmail-u: logo, dugme umesto linka, tekst kao rezerva | #156 |

## Posle objavljivanja

| Grana | O čemu je | PR |
|---|---|---|
| [Stabilniji testovi pošte](stable-smtp-tests.md) | Zaglavljena veza se ponavlja sa novim serverom, jedan sertifikat po procesu, a čuvar obara test koji bi dodirnuo pravu poštu | #167 |
| [Nadzor dostupnosti](health-endpoint.md) | `GET`/`HEAD /api/health` odgovara `ok` ili `unavailable` (baza), uz sopstvenu granicu i postupak za UptimeRobot | #168 |
| [Promena email adrese](email-change.md) | Kartica u Podešavanjima: link na novu adresu, upozorenje na staru, potvrda lozinkom koja odjavljuje sve uređaje; zauzeta adresa dobija isti odgovor | #169 |
| [Vizuelne greške na telefonu](mobile-visual-fixes.md) | Odsečena ikonica upozorenja, providan donji meni, prelom adrese, dugme „Gotovo“ van okvira, siva polja u tamnoj temi i dugački nazivi koji šire stranicu | #170 |
| [Serije bez veze](offline-set-queue.md) | Nova serija čeka na telefonu dok je server ne primi: id bira telefon pa ponovljeno slanje ne pravi duplikat, trening se ne završava dok serije čekaju, a upis serije ide pod zaključavanjem naloga | #171 |
| [Prijava otiskom ili licem](passkey-sign-in.md) | Uređaj dodat u Podešavanjima prijavljuje nalog otiskom ili licem; dodavanje traži lozinku, nova lozinka preko linka briše sve uređaje | #172 |
| [Paketi na 10.0.16](security-packages-10-0-16.md) | Microsoft paketi i `dotnet-ef` na 10.0.16, direktna referenca na zakrpljen `Microsoft.Bcl.Cryptography`, `css-what` 8.1.0, Dependabot samo za bezbednosna ažuriranja | #173 |
| [Odjava posle 1 sata](idle-sign-out.md) | Telefon odjavljuje posle 60 minuta bez dodira i posle prijave vodi na Trening; server gasi prijavu posle 4 sata bez obnavljanja (trening bez signala ne prekida prijavu), pristupni token traje 15 minuta, postojeće prijave skraćene migracijom | #174 |
| [Polja za unos](set-entry-fields.md) | Prazno polje ponavljanja više ne upisuje seriju od 1 ponavljanja, svedeni broj se vraća u polje, obrnut opseg u šablonu se ne čuva tiho, a „Nastavi na plan“ čuva otkucan 1RM (G1, G4, G6) | #175 |
| [Lažan rekord](false-personal-record.md) | Procena se poredi sa zapisom i upisuje na dve decimale, kao kolona: ista serija ponovljena nedelju kasnije više ne dobija oznaku rekorda (G2) | #176 |
| [Izlaz iz započetog treninga](cancel-workout-start.md) | „Otkaži početak“ dok nema serija, trening završen bez serija se beleži kao preskočen, tabla ističe trening u toku kao „Nastavi trening“, a pre drugog početka aplikacija pita (G3, G7) | #177 |
| [Datum plana i granice unosa](plan-date-and-input-bounds.md) | Plan mora da ima datum u roku od godinu dana od danas, podrazumevani početak je lokalni dan a ne UTC, a opterećenje je ograničeno na 1.000 kg pa procena više ne prelazi kolonu (G5, G10, G11) | #178 |
| [Poruke za naziv nove vežbe](exercise-name-errors.md) | Zauzet, prazan i predug naziv dobijaju svaki svoju poruku pre slanja; posle 409 se spisak učita ponovo, a polje dobija fokus da poruka bude na ekranu telefona (G9) | #179 |
| [Kartica vežbe kao zasebna komponenta](exercise-card-component.md) | Ekran treninga je podeljen: jedna vežba je komponenta, a ekran drži ono što zna za ceo trening; izgled izmeren element po element (isti), dodati testovi zamene | #180 |
| [Kucanje težine serije](typed-weight-input.md) | Težina se kuca (zarez ili tačka), van koraka se prihvata uz napomenu, dugo držanje + i − ubrzava; otkucana težina se ne gubi na dodir +, a čitač ekrana čuje novu težinu | #181 |
| [Prošli put i cilj po seriji](last-result-and-set-targets.md) | Kartica pokazuje serije iz poslednjeg trenažnog treninga iste vežbe, a na istoj težini i cilj po seriji: jedno ponavljanje više u najslabijoj seriji, čitano na ciljnoj rezervi i u opsegu | #182 |
| [Pitanje pre završetka treninga](finish-confirmation.md) | „Nisi uradio X i Y. Završi ipak?“ kad cele vežbe nemaju nijednu seriju; fokus na pitanje, i isto čekanje na serije kao glavno dugme | #183 |
| [Sažete kartice vežbi](compact-exercise-cards.md) | Otvorena je samo tekuća vežba, ostale su red sa serijama; beleška, zamena i uklanjanje u meniju sa tri tačke, obrazloženje serija iza ikonice. Trening u toku 5.572 → 1.619 px | #184 |
| [Zamena samo za ovaj trening](swap-for-today.md) | „Samo za ovaj trening“ pored „Do kraja bloka“; kartica piše „Danas umesto …“, a izbor vežbe bloka vraća je sa njenom težinom. Mesto u danu ostaje vežbi bloka | #185 |
| [Rezime posle treninga](session-summary.md) | Zbir sa trajanjem i tonažom, poređenje sa prošlim treningom istog dana, „nije odrađeno“, najava deload-a i razlog kad uz rekord težina pada; završen trening bez polja za unos | #186 |
| [Rezime bloka](block-summary.md) | Posle poslednjeg treninga: treninzi, tonaža, promena snage po vežbi i rekordi, pa „Napravi sledeći plan“; isti rezime u pregledu završenog bloka na strani Plan | #187 |
| [Lista treninga](workout-list-dates.md) | Dan uz svaki trening (odrađen nosi dan kad je odrađen), istaknut današnji, završene nedelje u jednom redu, povratak na isto mesto; „Unesi maksimume“ počinje vežbama bloka koje maksimum nemaju; svaka strana se otvara od vrha | #188 |
| [Čarobnjak za plan](plan-wizard-flow.md) | Prvo pitanje je broj dana nedeljno, pa predlog šablona i naziva; „Počni prvi trening“ posle pravljenja; „Napravi plan“ na svakom ličnom šablonu | #189 |
| [Kopiraj i izmeni šablon](template-copy-and-order.md) | Ugrađeni šablon kao polazište za lični, sa brojevima za izabran cilj; strelice za redosled vežbi u editoru | #190 |
| [Izmena i arhiviranje sopstvene vežbe](edit-own-exercise.md) | Sopstvena vežba se menja (tip samo dok nije u planu ili šablonu) i arhivira: ne nudi se, a istorija ostaje | #191 |
| [Vežbe na vreme](timed-exercises.md) | Plank i sopstvene vežbe u sekundama: broje se u volumen, a ne govore ništa o snazi, naporu ni umoru | #192 |
| [Vežbe i rekordi u analitici](analytics-exercise-menu.md) | Meni trenda počinje vežbama koje imaju procenu, od poslednje rađene; ručno unet maksimum piše „Uneto“, i svaki rekord ima svoj datum | #193 |
| [Brojevi i datumi na srpskom](serbian-number-formats.md) | Zarez za decimale, tačka za hiljade i isti oblici datuma na svim ekranima; podignutih 81,25 kg više ne piše kao 81.3 | #194 |
| [Srpski tekstovi](serbian-copy.md) | Mišići, oprema i dani ugrađenih šablona na srpskom, bez „Dashboard“ i „Onboarding“; uputstvo prati ekrane koji sada postoje | #195 |
| [Poruke o greškama na srpskom](serbian-errors.md) | Odbijanja naloga, pravila za polja i kratki odgovori servera više ne stižu na ekran na engleskom | #196 |
| [Naslovi strana, kontrast i logo](titles-contrast-logo.md) | Svaki ekran ima svoj naslov, tekst u svetloj temi je čitljiv svuda, a znak u zaglavlju ima 9 kB umesto 196 | #197 |
| [Objašnjenja na dodir](term-explanations.md) | RIR, e1RM, TM, deload i ocena umora se objašnjavaju tamo gde stoje, bez odlaska u uputstvo | #198 |
| [Serije i ponavljanja: merenje pre odluke](sets-and-reps-analysis.md) | Koliko serija i ponavljanja plan zaista traži, odakle dolaze, šta kaže literatura i koliko košta svaka varijanta; pravila nisu menjana | #199 |
| [Izolacije: manje serija i ponavljanja](isolation-sets-and-reps.md) | Izolacija ima 8–12 ponavljanja i najviše 4 serije u bloku snage, 5 u ostalim; blok u toku ostaje kakav je napravljen | #200 |
| [Dve složene vežbe za naprednog](advanced-two-compounds.md) | Napredni je u hipertrofiji imao jednu složenu vežbu po treningu, pa Upper/Lower nije imao veslanje; sada ima dve, a mrtvo dizanje van bloka snage najviše 4 serije | #201 |
| [Lični šablon prati ono što si upisao](custom-template-default.md) | Uz lični šablon čarobnjak prvo predlaže „Prati moj šablon“, a editor kaže u kojoj nedelji bloka upisani brojevi stoje | #202 |
| [Popust za broj serija](set-fatigue-allowance.md) | Težina iz maksimuma je 1% manja za svaku seriju posle prve, pa kasnije serije ređe idu do otkaza; maksimum se iz serija čita istim popustom, pa ko radi po planu ne gubi težinu iz bloka u blok | #205 |
| Dokumenti posle objavljivanja | Aplikacija je 1. 12. 2026 puštena na server: uputstvo, beleške o proverenom i indeks usklađeni sa stvarnim stanjem | #157 |

## Ako čitaš samo jedno

[Periodizacija po nedeljama](periodization-models.md) — to je bio najveći raskorak između
onoga što je bilo zamišljeno i onoga što je kod radio.

## Ako te zanima šta je pošlo naopako

Svaka strana ima odeljak o ograničenjima i ispravkama posle revizije. Najzanimljivije:

- [Stimulativni volumen](stimulative-volume.md) — jedna skala nije bila dovoljna;
  razdvajanje pitanja o stimulusu od pitanja o zamoru došlo je tek pošto je prva verzija
  pokvarila automatski deload.
- [Više šablona](more-templates.md) — korisnička vežba istog naziva mogla je da spreči upis
  sistemske i time zaključa generisanje plana **svim ostalim** korisnicima.
- [Nivo iskustva](experience-level.md) — pravilo je radilo ispravno, ali nije imalo čime da
  popuni trening; ograničenje je zatvorila tek sledeća grana.

## Bezbednost

Pregled cele aplikacije, ispravke i ono što ostaje otvoreno:

- [`../security.md`](../security.md) — šta je zatvoreno i kako je provereno
- [`../deployment-security.md`](../deployment-security.md) — koraci pri isporuci (TLS,
  sertifikati, nadogradnja postojeće baze)

| Grana | O čemu je | PR |
|---|---|---|
| `fix/session-data-leak` | Keširani maksimumi prethodnog korisnika preživljavali su odjavu | #12 |
| `fix/account-security` | Lozinke, ograničenje zahteva, nabrajanje naloga, promena lozinke | #13 |
| `fix/deployment-hardening` | Zaglavlja, kontejneri bez root-a, nalog baze, zavisnosti | #14 |
| [`fix/row-level-security`](row-level-security.md) | Vlasništvo reda se proverava i u sloju podataka, ne samo u svakom upitu | #16 |
| `fix/request-validation` | Neispravne vrednosti nabrajanja, neograničen email i lozinka, SQL u skripti baze | #17 |
| [`fix/transport-and-abuse`](transport-and-abuse.md) | Zaglavlja i na API-ju, TLS jednom naredbom, iteracije heširanja, zaštita od automata | #18 |
| `chore/supply-chain` | Razvojne zavisnosti, CI, gitleaks, obrisane rezervne grane | #19 |
