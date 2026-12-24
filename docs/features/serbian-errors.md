# Poruke o greškama na srpskom

Izveštaj o testiranju, odeljak „Jezik i formati“: ekran je na srpskom, a tri vrste odbijanja su mogle da stignu na
engleskom.

- **Identity.** Kad ugrađena provera naloga odbije adresu ili lozinku, njena poruka ide pravo na ekran. Adresu sa
  apostrofom („o'neil@…“) ekran prihvata, a Identity ne, pa je na kraju registracije pisalo „Username … is invalid, can
  only contain letters or digits.“ Sada piše koja slova i znakovi su dozvoljeni. Prevedene su samo poruke do kojih ova aplikacija može da dođe (`SerbianIdentityErrors`).
- **Pravila za polja.** Server uz „Model validation failed.“ šalje i pojedinačne poruke sa imenima iz koda, na primer
  „WeightKg must be between 0 and 1000.“ Ekran ih je ispisivao umesto prevedenog naslova. Sada piše „Uneti podaci nisu
  ispravni.“ Forme ista pravila proveravaju pre slanja i kažu ih svojim rečima, pa se ovo vidi samo kad se dve strane
  raziđu, kao kod imena od samih razmaka (ispod).
- **Kratki odgovori okvira**, kao „Not Found“ i „Bad Request“, imaju srpski tekst.

Uz to:

- Ime i lozinka od samih razmaka staju na svom pitanju u registraciji. Ranije su prolazili formu, a server ih je odbijao
  tek na kraju, posle svih osam ekrana.
- Dve istovremene registracije iste adrese, kad slanje pošte nije podešeno, dobijaju istu opštu poruku kao i svaka druga
  zauzeta adresa. Ranije je u tom trenutku pisalo da je adresa zauzeta, što registracija inače ne otkriva.
- „Sačekaj 21 sekundi“ je sada „Sačekaj 21 s“, bez padeža koji zavisi od broja.

Poruke za druge programe (izvoz, dnevnik, nazivi grešaka u odgovoru) ostaju na engleskom.
