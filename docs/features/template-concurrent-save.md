# Istovremeno čuvanje istog šablona

## Problem

Kada dva uređaja sačuvaju isti lični šablon u istom trenutku, drugi zahtev upisuje na osnovu
redova koje je prvi već zamenio. Korisnik je tada dobijao grešku servera. Isto je bilo kada se
šablon sačuva ili obriše dok ga drugi zahtev briše.

## Rešenje

Izmena prvo zaključa red samog šablona, pa tek onda zamenjuje dane. Bez toga su istovremena
izmena i brisanje držali po red koji onom drugom treba, i baza je jedno prekidala kao zastoj.
Sa tim redom brisanje sačeka izmenu pa obriše šablon, a izmena koja stigne posle brisanja je
sukob.

Upis koji je izgubio trku i dalje se ceo poništava, ali server odgovara sukobom (409). Pri
čuvanju ekran kaže da ništa nije sačuvano i da ponovno čuvanje zamenjuje tuđu izmenu; uneto
ostaje u editoru, a spisak iza njega se osvežava. Kada brisanje nema šta da obriše, bilo zbog
trke (409) ili zato što je šablon obrisan ranije (404), ekran kaže da je već obrisan i ponovo
učitava spisak. Ranije obrisan šablon je dotle davao poruku o bloku plana koji ga čeka.

Poruka o neuspelom čuvanju sada stoji uz dugme „Sačuvaj šablon“. Ranije je stajala na vrhu
ekrana, pa se na telefonu, sa dna editora, nije videla.

## Provera

- `CustomTemplateServiceTests`: izmena koju je pretekla druga izmena, izmena obrisanog šablona i
  dva brisanja; u bazi ostaje tačno ono što je ostavio zahtev koji je stigao prvi. Poseban test
  drži da je zaključavanje reda šablona prvi upis izmene.
- `custom-templates.spec.ts`: poruka i osvežen spisak pri sukobu kod čuvanja, poruka uz dugme, i
  brisanje već obrisanog šablona.
- Prva verzija popravke nije imala zaključavanje; na PostgreSQL-u su izmena i brisanje i dalje
  davali grešku servera (`40P01`, zastoj), što SQLite u testovima ne može da pokaže.

## Ograničenja

Sukob se prepoznaje samo kada se zahtevi preklope. Ako drugi uređaj sačuva svoju verziju kasnije,
iz editora otvorenog pre prve izmene, ona zamenjuje prvu bez upozorenja, kao i ranije.
