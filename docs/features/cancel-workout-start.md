# Izlaz iz započetog treninga i trening u toku na prvom mestu (G3, G7)

## G3: započet trening nije imao izlaz

**Šta se dešavalo.** Trening započet greškom nije mogao da se vrati na „Planirano“ niti da se preskoči
(preskakanje je dozvoljeno samo netaknutom treningu). Jedini izlaz je bio „Završi trening“, i on je
prolazio i **bez ijedne serije**. Takav trening se brojao kao odrađen, pa je nedelja učila granice volumena
kao da je odrađena u celosti, a nije.

**Sada:**
- **„Otkaži početak“** vraća trening na „Planirano“ dok u njemu nema nijedne serije (`POST
  /api/sessions/{id}/cancel-start`). Provera i promena idu pod istim zaključavanjem naloga pod kojim se
  upisuju serije, a UPDATE je uslovan („u toku i bez serija“), pa serija upisana u međuvremenu ne može da
  promakne. Sa upisanom serijom server odgovara 409: početak tada više nije greška nego trening.
  Na ekranu se dugme nudi samo dok nema nijedne serije, ni one koja čeka na telefonu, i tek kad nijedna
  izmena serije nije u toku. Dok se početak otkazuje, unos serija je zatvoren, a server sada **odbija seriju
  u planiran trening** (409), pa ni serija iz reda drugog uređaja ne može da završi u treningu vraćenom na
  plan. Uslovni UPDATE koji ne promeni red takođe vraća 409, a ne uspeh.
- **„Završi trening“ bez ijedne serije** beleži trening kao **preskočen**, ne kao odrađen
  (`SessionLifecycle.StatusOnFinish`). Preskočen trening, kao i do sada, zatvara nedelju (ocena umora,
  prelazak na sledeći blok), ali je ne pušta da uči granice volumena (`TeachesVolume`). Nema procene
  maksimuma ni progresije. Ako je baš taj trening zatvorio nedelju ili blok, odgovor to javlja kao i
  običan završetak (auto-deload, sledeći blok). Ekran to kaže unapred, uz dugme: „Još nema nijedne
  serije. Ako sada završiš, trening se beleži kao preskočen, a ne kao odrađen.“ Ocena umora se dok nema
  serija ne nudi, jer se za preskočen trening ne čuva.
- Zajednički deo preskakanja (uslovni UPDATE, ocena umora, sledeći blok) je izdvojen u
  `SettleAsSkippedAsync`; koriste ga „Preskoči“ i prazan završetak.

## G7: trening u toku nije bio istaknut

**Šta se dešavalo.** „Sledeći trening“ je pokazivao prvi nezavršen trening redom, pa je raniji planiran
istiskivao započet trening iz kasnije nedelje. Dva treninga su mogla da budu u toku odjednom, bez
upozorenja.

**Sada:**
- Tabla ističe **trening u toku** gde god da je u bloku, sa oznakom „Nastavi trening“; bez njega, prvi
  planiran sa oznakom „Sledeći trening“.
- „Započni trening“ prvo proveri da li u bloku već traje drugi trening (plan iz keša ili sa servera; ako
  čitanje ne uspe, trening se započinje kao ranije). Ako traje, pita: „Trening „Dan 1, nedelja 3“ je već u
  toku. Započni i ovaj?“, uz „Nastavi započeti“, „Započni i ovaj“ i „Ne sada“. Plan se za to pitanje uvek
  čita sa servera, jer keš ume da zastari. Server dva treninga u toku i dalje dozvoljava; ovo je pitanje,
  ne zabrana.

## Šta otkazivanje ne vraća unazad

Dok je trening „u toku“, neke odluke ga preskaču kao već započet: auto-deload ne pada u nedelju koja je
počela, a zamena ili dodavanje vežbe ne menjaju započet trening. Otkazivanje vraća samo status; odluke
donete dok je trening bio započet ostaju. To je retko (treba otkazati početak posle takve odluke), a
potpuno rešenje bi značilo da sva ta pravila trening u toku bez serija smatraju nezapočetim. Zapisano
kao poznato ograničenje.

## Nađeno uživo, pa u pregledu

„Nastavi započeti“ je prvo menjao samo adresu: ruter za istu rutu sa drugim id-jem zadržava komponentu, a
ekran treninga id čita jednom (`snapshot`). Adresa je pokazivala treću nedelju, a ekran i dugmad su ostali
na četvrtoj. Prva ispravka je išla preko `/workout` bez upisa u istoriju; pregled je našao da dugme
„nazad“ vraća istu grešku u drugom smeru. Rešenje u korenu je `SessionRouteReuseStrategy`
(`core/routing`): za rutu `session/:id` ruter komponentu ne zadržava kad se id promeni, ni napred ni
nazad; sve ostale rute rade kao do sada. Test proverava i pravilo i to da ga aplikacija registruje.

## Provera

- Server 2296 → 2306 testova (`SessionLifecycleTests`, `SessionCompletionTests`: otkazivanje bez serija,
  odbijeno otkazivanje sa serijom, prazan završetak kao preskočen i bez učenja nedelje, serija odbijena u
  planiranom treningu). Klijent 731 → 745
  (`workout-dashboard.spec.ts` nov, ekran treninga: dugme, prazan završetak, pitanje, prelaz). `npm run build`
  prolazi; `workout-session.scss` je na 6,86 kB (upozorenje na 6, tvrda granica 8).
- **Revert merenja:**

  | Vraćeno | Pada |
  | --- | --- |
  | Prazan završetak opet „Završeno“ (domen) | 2 |
  | Otkazivanje dozvoljeno i sa serijama (servis) | 1 |
  | Stari ekran treninga | 5 od 6 novih (šesti, „ne nudi kad ima serija“, prolazi i na starom); merenje je iz prvog kruga |
  | Stara tabla | 1 |

- **Uživo** (lokalni API i web, test nalog, 375 px, bez prelivanja):
  - započet trening bez serija: napomena i „Otkaži početak“ iznad „Završi trening“;
  - tabla: treća nedelja „Nastavi trening“ / „U toku“;
  - četvrta nedelja, „Započni trening“ dok treća traje: pitanje, trening nije započet; „Nastavi započeti“
    otvara treću nedelju (posle ispravke iznad);
  - „Otkaži početak“: server „Planned“; ponovni početak bez pitanja; „Završi trening“ bez serija: server
    „Skipped“, ekran „Ovaj trening je preskočen“, bez rezimea.
