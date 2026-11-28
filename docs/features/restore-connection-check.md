# Vraćanje baze: šta se računa kao veza

Skripta za vraćanje ponekad je odbijala rad porukom da je neko povezan na bazu, iako nije bio niko. Zbog
toga je jednom pao test rezervnih kopija u CI-ju; ponovno pokretanje je prošlo.

## Uzrok

Brojala se svaka veza na bazu u jednom trenutku. Na bazi koju niko ne koristi povremeno se pojave dve:

- provera zdravlja baze (`pg_isready`, na svakih 5 sekundi), koja traje nekoliko milisekundi;
- automatsko čišćenje baze (autovacuum).

Koja od te dve je bila u CI-ju ne zna se, jer poruka nosi samo broj. Obe su viđene na probnoj bazi.

## Šta se radi sada

- Broje se sve veze osim radnika automatskog čišćenja, koje PostgreSQL pri preimenovanju baze prekida
  sam. Veza za replikaciju se i dalje broji, jer bi preimenovanje zaustavila tek posle celog posla.
- Ako veza postoji, skripta to napiše i čeka do 10 sekundi da se zatvori, pa tek onda odbija. Isto važi
  za proveru neposredno pre zamene baza. Rok se menja sa `CONNECTION_WAIT_SECONDS` (0 do 9999), uz
  `docker compose run -e`; neispravna vrednost zaustavlja skriptu pre ijednog posla.

Zaštita ostaje ista: veza koja ostaje otvorena i dalje zaustavlja vraćanje, a prava baza se ne dira.

## Provera

`scripts/test-backup.py` namerno usporava automatsko čišćenje, tako da je radnik sigurno povezan, i
zatvara vezu klijenta tek kada skripta kaže da čeka. Za proveru pred zamenu baza usporava brisanje
prijava u privremenoj bazi vraćanja i tada se poveže.
