-- Jednom nalogu prestaje da se traži potvrda adrese: korisnik se prijavljuje lozinkom i čišćenje ga ne
-- briše. Koristi se kada poruka za potvrdu ne stiže, i tek pošto je provereno da adresa pripada toj
-- osobi. Ostali nalozi se ne diraju. Test SkipEmailConfirmationScriptTests izvršava ovaj fajl.
--
--   docker compose exec -T db sh -c 'psql -U "$APP_DB_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 -v email="$0"' \
--     adresa@primer.rs < deploy/skip-email-confirmation.sql
UPDATE "AspNetUsers"
SET "EmailConfirmationRequestedAtUtc" = NULL
WHERE "NormalizedEmail" = upper(:'email')
  AND NOT "EmailConfirmed"
  AND "EmailConfirmationRequestedAtUtc" IS NOT NULL;
