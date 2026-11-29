# Istovremeno čuvanje istog šablona

## Problem

Kada dva uređaja sačuvaju isti lični šablon u istom trenutku, drugi zahtev upisuje na osnovu
redova koje je prvi već zamenio. Korisnik je tada dobijao grešku servera. Isto je bilo kada se
šablon sačuva ili obriše dok ga drugi zahtev briše.

## Rešenje

Takav upis se i dalje ceo poništava, ali server odgovara sukobom (409). Ekran šablona kaže da
ništa nije sačuvano, odnosno obrisano, zato što je šablon u istom trenutku menjan na drugom
mestu. Pri čuvanju uneto ostaje u editoru; pri brisanju se spisak ponovo učitava.

## Provera

- `CustomTemplateServiceTests`: izmena koju je pretekla druga izmena, izmena obrisanog šablona i
  dva brisanja; u bazi ostaje tačno ono što je ostavio zahtev koji je stigao prvi.
- `custom-templates.spec.ts`: poruka pri sukobu kod čuvanja i kod brisanja.

## Ograničenja

Sukob se prepoznaje samo kada se zahtevi preklope. Ako drugi uređaj sačuva svoju verziju kasnije,
iz editora otvorenog pre prve izmene, ona zamenjuje prvu bez upozorenja, kao i ranije.
