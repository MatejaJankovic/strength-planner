# Vežbe i rekordi u analitici

Meni e1RM trenda je nudio ceo katalog po abecedi, pa se ekran otvarao vežbom koju možda nikad nisi radio. Lični rekord je uz
ručno unet maksimum pisao „Postignuto“ i datum unosa, kao da je tog dana podignut.

## Šta je promenjeno

- **Meni trenda** ima dve grupe. Prvo idu vežbe koje imaju bar jedan maksimum, od poslednje rađene, i ekran se otvara
  prvom od njih. Ispod su ostale, „Još bez procene“.
- **Redosled gleda poslednju seriju, a ne poslednju procenu.** Izolacija sa 15 ponavljanja procenu ne daje, a ipak je
  rađena. Vežba koja ima samo unet maksimum, a nijednu seriju, ide iza svih rađenih. Kad se plan obriše, serije odlaze sa
  njim, a procene ostaju, pa se za svaku vežbu gleda ono što je novije: poslednja serija ili poslednja procena.
- **Arhivirana sopstvena vežba** ostaje u prvoj grupi dok ima istoriju, a u drugoj je nema.
- **Rekord:** uz ručno unet maksimum piše „Uneto“, uz ostale „Postignuto“. Kad su unet i podignut maksimum isti broj, računa
  se podignut.
- **Svaki broj ima svoj datum.** Ranije je jedan datum stajao za oba, i to kasniji. Serija od 100 kg iz novembra je tako
  uz maksimum unet u decembru dobijala decembarski datum.
- **Datum procene je dan dizanja.** Procena se upisuje kad se trening završi, a to može biti sutradan. Rekord i grafik
  zato čitaju dan poslednje serije te vežbe u tom treningu, kao i istorija treninga; upisan podatak se ne menja. Procena bez
  veze sa treningom (plan je obrisan, ili je upisana pre nego što je veza uvedena) zadržava dan kad je upisana.
- **Poslednja vrednost na grafiku** se zove „Poslednji maksimum (unet)“ ako je uneta ručno.

Maksimum izračunat iz test-serije na strani „Poznati maksimumi“ nije unet ručno: izveden je iz podignute serije, pa piše
„Postignuto“. Datum je dan prijave, jer obrazac ne pita kad je serija podignuta.

## Usput ispravljeno

Uputstvo je tvrdilo da se promena pored poslednje vrednosti računa prema prethodnoj. Računa se od prve vrednosti na
grafiku, i sada tako piše.

## Provera

Pravilo o redosledu i oznaci je na serveru (`GET /api/analytics/e1rm`, `GET /api/analytics/prs`) i ima servisne testove
(`PersonalRecordServiceTests`); prikaz ima testove u `e1rm-trend.spec.ts` i `pr-list.spec.ts`.
