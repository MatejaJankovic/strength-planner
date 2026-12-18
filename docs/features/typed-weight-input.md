# Kucanje težine serije

Izveštaj o testiranju, ekran treninga, „Kucanje težine“. Težina je bila samo prikaz sa dugmadima + i −:
- za vežbe bez maksimuma trebalo je 5 do 14 dodira, a do 80 kg od nule 32;
- težina van koraka (81 kg uz korak od 2,5 kg) nije mogla ni da se unese.

## Šta je sada

- **Broj je polje.** Na telefonu otvara tastaturu sa decimalnim zarezom (`inputmode="decimal"`), a
  dodir označi ceo broj, pa se odmah kuca nov. Zarez i tačka su ista decimala. U desktop Chrome-u je polje
  tipa `number` progutalo zarez, pa je „142,5“ postajalo 1425 (to je nađeno ranije u ovoj rundi). Zato je
  polje tekstualno, a broj čita `commitNumber`, isto kao kod ponavljanja.
- **Prazno ili nečitljivo polje zadržava težinu** i vraća je u polje. Granice 0 i 1.000 kg i dve decimale
  (koliko čuva baza) se takođe vraćaju u polje: 1200 postaje 1000,0, a 80,567 postaje 80,57.
- **Težina van koraka se prihvata**, jer je možda tako stvarno podignuta. Ispod polja tada piše: „Van
  koraka od 2,5 kg: „−“ vodi na 80,0, „+“ na 82,5 kg.“ Plus i minus i dalje idu po koraku, pa prvi dodir
  vraća na mrežu.
- **Dugo držanje + ili −** posle 0,45 s počinje da ponavlja korak, prvih osam puta na 110 ms, a zatim na
  45 ms. Od nule do 80 kg to je oko 2,3 s držanja (0,45 + 7 × 0,11 + 24 × 0,045), umesto 32 dodira. Klik koji pregledač pošalje posle puštanja ne dodaje
  još jedan korak. Držanje ne bira tekst i ne otvara meni (`touch-action`, `user-select`,
  `contextmenu`).
- **Upozorenje za 0 kg** na opterećenoj vežbi ostaje kakvo je bilo.
- Prikaz koristi zarez: 80,0, 77,5, 81,25. Vlasnik je izabrao format „77,5 kg“ za celu aplikaciju (korak 6
  plana), a polje u koje se kuca zarez treba da ga i pokazuje.

## Šta je provera uživo našla

Polje je prvo imalo `width: 5ch` uz `field-sizing: content`, i ostajalo je široko 134 px šta god da piše,
pa je „102,25“ bilo odsečeno. Izričita širina poništava `field-sizing`. Sada je širina polja širina broja
(63 px za „0,0“, 140 px za „1000,0“). U pregledaču koji ne zna za `field-sizing` polje se skuplja u redu
(161 px), pa ni tamo ništa nije odsečeno. Stranica nema horizontalni pomeraj.

## Provera

- **Testovi stepera:** kucanje sa zarezom i tačkom, van koraka sa napomenom, prazno i nečitljivo, granice i
  decimale, kratak dodir, držanje sa ubrzanjem, i držanje − koje staje na nuli.
  - Bez gutanja klika posle držanja pada 1 test (82,5 umesto 80).
  - Bez zaokruživanja na dve decimale pada 1.
  - Stari steper se uz nove testove ni ne prevodi, jer nema konstante koje testovi uvoze.
- **Uživo na 375 px**, na treningu u toku:
  - „142,5“ otkucano tastaturom ostaje 142,5, a pomoć za ploče se preračuna (25 + 25 + 10 + 1,25 po
    strani);
  - 81 pokaže napomenu o koraku;
  - držanje + dve sekunde ide od 81,0 preko 82,5 do 135,0, ubrzavajući, a klik posle puštanja ne dodaje
    ništa;
  - serija na 81 kg se upiše kao „81 kg × 7“, server je čuva kao 81, a posle je obrisana;
  - na završenom treningu su polje i dugmad ugašeni i nema napomene.

## Šta je pregled našao

- **Otkucana težina se gubila na telefonu.** Na dodir pregledač šalje pritisak, puštanje i klik u istom
  zadatku. Polje se zato potvrdi tek u trenutku dodira na +, pre nego što ekran osveži težinu. Korak je
  išao od stare vrednosti: 60, otkucano 80, pa + je davalo 62,5, a serija bi se upisala na 62,5. Steper
  sada pamti šta je sam poslao dok mu ekran to ne vrati, i od toga računa korak. Bez toga pada 1 test.
- **Čitač ekrana više nije čuo novu težinu.** Stari prikaz je bio `<output>`, koji to javlja sam, a polje
  za kucanje ne javlja. Dodat je skriven `aria-live` red sa težinom i napomenom o koraku, a napomena je
  vezana za polje (`aria-describedby`).
- **iOS Safari gasi ugašeno polje** na `opacity: 0.4`. Pomnoženo sa 0,72 to je oko 1,9:1 kontrasta na
  završenom treningu. Polje sada zadržava punu boju, kao stari prikaz.
- **Gutanje klika posle držanja je bilo zastavica**, pa je, kad klik ne stigne (dugme se ugasi na nuli),
  progutan sledeći pritisak tastera. Sada važi samo 400 ms posle puštanja. Bez roka pada 1 test.
- **Korak sa nulom posle zareza** (1,05 kg, moguć samo direktnim pozivom API-ja) pisao se kao „15 kg“.
- **Na 320 px „1000,0“ je bilo odsečeno.** Broj od šest znakova sada ide manjim slovima, pa uživo na 320 px
  ništa nije odsečeno, a i ovde se čuje „1000,0 kg“.
- **Ostaje, zapisano:** na desktopu klik pravo na „Dodaj seriju“ posle kucanja potvrdi polje. Ako se tada
  pojavi ili nestane napomena o koraku, dugme se pomeri između pritiska i puštanja, i klik se izgubi.
  Na telefonu se to ne dešava, jer dodir stiže u jednom zadatku.

## Provera ispravki

Još jedna provera, ovaj put samo ispravki, našla je grešku u mojoj ispravci za izgubljenu težinu.
- **Šta je bilo pogrešno.** Poslata težina je ostajala zapamćena i pošto ju je ekran već preuzeo. Vraćala
  se kad ekran opet postavi težinu od koje je krenula, što se dešava pri izmeni serije, zameni vežbe,
  početku treninga i povratku iz preskakanja. Primer: 60, pa + na 62,5, pa izmena serije sa 60 kg. Polje
  pokazuje 60, a + je davao 65. Otkucana težina jednaka zapamćenoj se tiho gubila.
- **Ispravka.** Zapamćena težina se sada briše čim ekran pošalje bilo koju novu.
  - Test pada bez brisanja.
  - Uživo: 60, + na 62,5, izmena serije na 60, pa + daje 62,5.
- **Čitač ekrana.** Kartice su se same javljale čitaču ekrana kad trening počne ili se završi, jer se
  napomena o koraku gasila zajedno sa unosom. Javljanje sada ne zavisi od toga da li je unos ugašen (test
  pada bez toga).

Testovi stepera: 17. Klijent 772 → 787.