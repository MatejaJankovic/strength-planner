# Srpski tekstovi

Izveštaj o testiranju, odeljak „Jezik i formati“: aplikacija je na srpskom, a mišići, oprema i nekoliko naslova su
stajali na engleskom, jer takvi stižu iz baze.

## Šta je promenjeno

- **Mišići i oprema**: „Grudi“, „Zadnja loža“, „Bočni deltoid“, „Šipka“, „Sajla“ u statistici, na ekranu „Vežbe“, pri
  dodavanju vežbe i u rezimeu treninga. Mišići stoje stalnim redom, glave istog mišića jedna do druge; ranije su bili po
  engleskoj abecedi.
- **Dan ugrađenog šablona**: „Dan A“ umesto „Day A“.
- **Naslovi**: „Statistika“ (dugme se već tako zvalo, a ekran „Analitika“), „Pregled“ umesto „Dashboard“, „Maksimumi“
  umesto „Onboarding“, „Rekord“ umesto „PR“.
- **Rečenice**: „upisuješ“ umesto „loguješ“, „trening“ umesto „sesija“, „maksimum“ tamo gde je stajalo samo „1RM“ bez
  objašnjenja. Tekst o temi i prijavi otiskom kaže „uređaj“, jer važi i na računaru.
- **Množina**: „42 vežbe u katalogu“, „1 dan · 3 vežbe“, „Promašeno 1 ponavljanje“, „2 mišićne grupe“.
- **Slogan** u opisu instalirane aplikacije je isti kao u zaglavlju: „Planiraj. Kidaj. Napreduj.“

Uputstvo je usklađeno sa ekranima: navigacija ima tri stavke (statistika se otvara sa profila), predlog težine ima tri
izvora, završetak pita za neodrađene vežbe, a posle poslednjeg bloka stoji „Napravi sledeći plan“.

## Šta ostaje na engleskom, i zašto

- **Upper/Lower, Push/Pull/Legs i Full Body.** Tako se ti rasporedi zovu i u teretani, i po tim nazivima se nalaze u
  uputstvu i u literaturi. Zato i trening ostaje „Upper A“.
- **Nazivi vežbi, RIR, e1RM i deload.**
- **Izvoz podataka**, koji je za druge programe.

## Kako je napravljeno

Prevod je samo u prikazu, u `shared/domain-labels.ts`. Baza, pravila, vrednosti u listama za izbor i zahtevi ka serveru
nose izvorne nazive: po njima rade koraci opterećenja, balansiranje i deload, a serije koje čekaju slanje na telefonu ih
već nose. Jedini izuzetak je lični šablon: kad se kopira ugrađeni, ili otvori ranije sačuvana kopija, ime dana u editoru
je srpsko i tako se i čuva.

Prevodi se ceo naziv, pa „Day off“ u ličnom šablonu ostaje kakav je napisan.

`ClientLabelTests` na serveru poredi katalog sa tim fajlom: nova mišićna grupa ili oprema bez srpskog naziva obara test,
umesto da se na ekranu pojavi na engleskom.
