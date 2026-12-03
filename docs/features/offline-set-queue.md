# Serije se ne gube kad pukne veza

## Problem

Serija koja nije stigla do servera nestajala je sa ekrana uz poruku „Serija nije sačuvana", pa se unosila ponovo. A
ako je server seriju upisao i izgubio se samo odgovor, ponovni unos je pravio duplikat.

## Šta radi

- Svaka **nova** serija ide u red na telefonu (jedan `localStorage` zapis po seriji, pod nalogom), pa se šalje: odmah,
  kad se veza vrati, kad se aplikacija otvori, kad se vrati na ekran, ili na „Pošalji sada". Jedna po jedna, redom
  unosa, jer od redosleda zavise broj serije i kalibraciona serija.
- **Id serije bira telefon.** Ponovljeno slanje sa istim id-em dobija već upisanu seriju. Uz to idu vežba (ako je u
  međuvremenu zamenjena, server odbija umesto da upiše pod pogrešnu) i starost serije (upisuje se kad je urađena, ne
  kad je stigla; starost, a ne vreme, da pogrešan sat telefona ne smeta; najviše 30 dana).
- Nesposlata serija se menja i briše na telefonu. Izmena i brisanje već poslatih i dalje traže vezu.
- „Završi trening" i „Sačuvaj ispravku" čekaju da se red tog treninga isprazni.
- Serija koja stigne u trening **završen** dok je čekala, a koji još može da se ispravi, upisuje se kao ispravka i
  nosi vreme poslednje serije treninga, a ne svoju starost; preračun čeka čuvanje ispravke (ili se radi sam pre
  sledećeg treninga).
- Odbijena serija (400, 404, 409) ostaje sa razlogom i dugmadima „Pokušaj ponovo" / „Odbaci"; ostale idu dalje. Bez
  odgovora, 408, 429 i 5xx se čeka sa sve dužim razmacima; posle tri greške servera za istu seriju nudi se „Odbaci".
- Istek prijave ostavlja serije za isti nalog; drugi nalog ih ne vidi i ne šalje. Odjava prvo šalje, pa pita pre
  brisanja. Brisanje naloga ih briše.
- Server: dodavanje, izmena i brisanje serije idu pod istim zaključavanjem naloga kao završavanje treninga, pre
  ikakvog čitanja. Ranije je serija mogla da upadne pored završavanja koje je serije već prebrojalo, a dve istovremene
  serije da dobiju isti broj.

## Pravila koja sprečavaju gubitak i duplikat

Svako ima test u `set-queue.service.spec.ts` ili `QueuedSetTests`.

- „Pokušano" se zapiše **pre** slanja: ako se aplikacija ugasi usred slanja, server seriju možda ima. Brisanje takve
  serije je prvo ponovo pošalje (i tako nađe), pa obriše; 404 pri brisanju je uspeh.
- Server **prvo** traži ponovljen id, pa tek onda proverava vežbu i status treninga. Zato odbijanje serije koja je
  obrisana na telefonu znači da je server nema, pa se zaboravlja.
- Izmene se prate brojem, ne poređenjem vrednosti: server ume sam da postavi „otkaz", pa bi poređenje slalo u krug.
- Serija izlazi iz reda samo na pravi odgovor; zahtev prekinut zbog kraja prijave ne odgovara ništa.
- Učitavanje koje se preklopilo sa potvrdom se ponavlja, da ekran ne izgubi upravo potvrđenu seriju.

## Šta je pregled našao (i ispravljeno)

Tri agenta su čitala kod iz tri ugla, četvrti je pokušavao da im nalaze opovrgne testom; sedam je ponovljeno testom.

- **Dupli dodir na „Sačuvaj izmenu"** serije koja čeka pravio je duplu seriju: dugme odmah opet postaje „Dodaj
  seriju", a zaštita je pamtila samo dodavanja.
- Serija ispravke koja stigne kad ekran nije u režimu ispravke ostavljala je ekran bez ponuđenog čuvanja.
- „Odbaci" dok je slanje u toku sklanjao je seriju sa ekrana, a server ju je upisao.
- Neuspelo brisanje poslate serije vraćalo je ceo stari spisak i brisalo sa ekrana serije potvrđene u međuvremenu
  (greška starija od reda, koji joj je dodao drugog pisca).
- Izmena serije čije je brisanje server odbio ju je brisala.
- „Započni" nije uzimalo zaključavanje naloga, pa je serija ispravke mogla da se upiše između provere nesačuvane
  ispravke i zatvaranja prozora (starija trka; pokazana simuliranim preplitanjem na SQLite-u).
- Uputstvo i politika privatnosti nisu tačno opisivali šta se dešava sa serijom u završenom treningu i šta se čuva
  na telefonu.

## Provereno

- Server 2227 testova (23 nova). Vraćanje pravila: bez prepoznavanja ponovljenog id-a padaju 3 testa, bez provere
  vežbe 1, bez zaključavanja pri dodavanju 3.
- Klijent 663 testa.
- Na pravom PostgreSQL-u, preko pokrenutog API-ja: 12 istovremenih dodavanja na istu vežbu dobilo je brojeve 1-12;
  8 istovremenih sa istim id-em napravilo je jednu seriju; serija ispravke i „Započni" sledećeg treninga poslati
  zajedno: oba uspela, prozor zatvoren i bez nesačuvane ispravke.
- Uživo na 375 px, sa ugašenim API-jem: tri serije dodate (jedna izmenjena, jedna obrisana), dugme „Čeka slanje
  serija"; posle paljenja su u bazi tačno dve, sa vremenom kad su unete. Ista dva zahteva poslata još dva puta: u bazi
  i dalje dve. Odjava sa nesposlatom serijom pita; posle osvežavanja bez servera traka i dalje pokazuje seriju koja
  čeka, i ona posle stigne jednom. Serija sa 500 ponavljanja ostaje označena kao neprihvaćena, „Odbaci" je skida i
  trening se završava.

## Granice

- Aplikacija bez ikakve veze ne može da se otvori (nema service workera, namerno).
- Serija čiji se odgovor izgubio, pa je obrisana na **drugom** uređaju pre ponovnog slanja, vraća se.
- API i web moraju da se isporuče zajedno: stari API zanemaruje id, pa bi ponovljeno slanje napravilo duplikat.
- Ako pregledač obriše memoriju (malo prostora, privatni prozor), serije koje čekaju se gube; kad upis na telefon ne
  uspe, aplikacija to kaže.
