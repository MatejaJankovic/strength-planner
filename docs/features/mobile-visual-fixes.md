# Vizuelne greške na telefonu

Spisak je stigao sa tri snimka ekrana sa telefona, posle objavljivanja. Menja se samo izgled u klijentu.

## Greške sa snimaka

| Šta se videlo | Uzrok | Ispravka |
|---|---|---|
| Trougao u narandžastom upozorenju na ekranu treninga bio je odsečen | Ikonica pored dugog teksta u `flex` redu se sužavala, a znak se i dalje crtao u punoj veličini | `mat-icon { flex-shrink: 0 }` za celu aplikaciju; ikonice tog upozorenja i napomene o proceni sada su iste veličine kao susedne |
| Tekst se video kroz donji meni | Pozadina menija bila je 8% providna | Neprozirna pozadina |
| Dugačka email adresa na profilu lomila se usred domena („@gm / ail.com“) | `overflow-wrap: anywhere` bez boljeg mesta za prelom | Komponenta `app-email-address` nudi prelom (`<wbr>`) ispred znaka `@`; tekst adrese je isti, bez razmaka |
| „Gotovo“ na ekranu „Izmeni profil“ izlazilo je iz okvira dugmeta | Zaglavlje podekrana davalo je radnji tačno 44 px | Dugme se širi prema tekstu, a kolone zaglavlja su `1fr auto 1fr` |

## Iste vrste grešaka na drugim mestima

Pregled je pokazao da su ispravljena samo mesta sa snimaka. Posle pretrage celog klijenta:

- **Siva polja u tamnoj temi** (ponavljanja, 1RM, zamena vežbe): polje bez sopstvene pozadine crta pregledač svojom
  sivom. Jedno opšte pravilo u `styles.scss`, ispod svih pravila komponenti (`:where`), daje poljima boje teme.
  U svetloj temi ostaju bela.
- **Dugačak naziv bez razmaka** (plan, dan, vežba, šablon, prezime) širio je celu stranicu. `break-word` tu ne
  pomaže u mreži i `flex` redu, pa postoji klasa `user-text` sa `overflow-wrap: anywhere`.
- **Zamena vežbe**: padajući meni bio je širok kao najduža opcija.
- Dugačko prezime ulazilo je pod dugmad na profilu; strelica nazad na ekranu treninga sužavala se; „3×8-12“ se
  lomilo u dva reda pored dugog naziva.
- Email na ekranu Podešavanja i kao naslov profila bez imena lomi se kao i na profilu. Naslov-adresa je manji,
  a čitač ekrana dobija celu adresu (`aria-label`), jer mesto preloma ume da pročita kao razmak.

## Šta je izmereno

- Prva verzija ispravke zaglavlja imala je obe bočne kolone fiksno 5,5 rem. Na 320 px se „Izmeni profil“ tada
  lomio u dva reda.
- „Gotovo“ je uz to dok se čuva pisalo „Čuvam…“, šire od dugmeta, pa se naslov na 320 px pomerao 12 px. Natpis
  se sada ne menja; dugme tada izbledi.
- Stilovi dugmeta „Gotovo“ u `profile-edit.scss` (plava pozadina) nisu se ni primenjivali: pravilo zaglavlja je
  jače. Obrisani su; izgled je isti kao do sada.
- **Prva merenja širine bila su pogrešna metoda.** U emulaciji telefona `innerWidth` raste zajedno sa sadržajem,
  pa `scrollWidth - innerWidth` daje nulu i kada stranica izlazi iz ekrana. Meri se prema
  `documentElement.clientWidth`. Tako se videlo da naziv plana i posle prve ispravke širi stranicu na 542 px:
  starije globalno pravilo za taj naslov imalo je `break-word`. Slično je pravilo uređivača šablona nadjačavalo
  klasu `user-text` (stranica 685 px).
- Provereno na 320 px u tamnoj temi, sa nazivima od 50 do 80 znakova bez razmaka: trening i zamena vežbe, spisak
  treninga, plan i čarobnjak, šabloni i uređivač, vežbe, 1RM, pregled posle treninga, istorija, analitika,
  profil. Ni na jednom nema vodoravnog pomeranja.
- Na najužim telefonima veoma dugo prezime ili deo adrese ispred `@` i dalje se lome usred reči, jer je kolona
  pored slike uska. Domen ostaje ceo.
- **Klasa `user-text` je uz to pokvarila kratke nazive.** Pošto dozvoljava prelom bilo gde, čipovi u redu
  sledećeg treninga su na 320 px stisnuli „Upper“, „Lower“ i „Grudi“ u dva dela. Nađeno pregledom; moja provera
  je to promašila jer je plan na kome sam merio imao druge nazive. Kolona sa nazivom sada drži bar 7,5 rem, a u
  istoriji datum silazi ispod dugačkog naziva.
- Provera kontrasta teme (`scripts/check-theme-contrast.py`): nijedan par ispod praga.
- Klijent 611 testova, server 2204, produkcioni build prolazi. Raspored i boje testovi bez crtanja ne mogu da
  vide: provereni su samo na ekranu.
- Nije provereno na samom telefonu: server se ažurira kada vlasnik odluči.
