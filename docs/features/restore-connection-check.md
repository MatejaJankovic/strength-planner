# Vraćanje baze: šta se računa kao veza

Skripta za vraćanje ponekad je odbijala rad porukom da je neko povezan na bazu, iako nije bio niko. Zbog
toga je jednom pao test rezervnih kopija u CI-ju; ponovno pokretanje je prošlo.

## Uzrok

Brojala se svaka veza na bazu u jednom trenutku. Na bazi koju niko ne koristi povremeno se pojave dve:

- provera zdravlja baze (`pg_isready`, na svakih 5 sekundi), koja traje nekoliko milisekundi;
- automatsko čišćenje baze (autovacuum).

Koja od te dve je bila u CI-ju ne zna se, jer poruka nosi samo broj. Obe su viđene na probnoj bazi.

## Šta se radi sada

- Broje se samo veze klijenata. Automatsko čišćenje PostgreSQL pri preimenovanju baze prekida sam.
- Ako veza postoji, skripta to napiše i čeka do 10 sekundi (`CONNECTION_WAIT_SECONDS`) da se zatvori, pa
  tek onda odbija. Isto važi za proveru neposredno pre zamene baza.

Zaštita ostaje ista: veza koja ostaje otvorena i dalje zaustavlja vraćanje, a prava baza se ne dira.

## Provera

`scripts/test-backup.py` namerno usporava automatsko čišćenje, tako da je radnik sigurno povezan, i
zatvara vezu klijenta tek kada skripta kaže da čeka. Bez bilo koje od dve izmene taj deo testa pada.
