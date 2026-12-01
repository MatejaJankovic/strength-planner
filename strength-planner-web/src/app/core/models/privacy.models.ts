/** Deo politike privatnosti koji zavisi od servera na kom aplikacija radi. */
export interface PrivacyNoticeDto {
  /** Datum od kog važi tekst, `GGGG-MM-DD`. */
  version: string;
  /** Null kada server nema podešeno ko je rukovalac. */
  controllerName: string | null;
  contactEmail: string | null;
  /** Server pravi rezervne kopije baze, pa obrisani podaci u njima traju dok one ne isteknu. */
  backupsEnabled: boolean;
  /** Server šalje poštu, pa je servis za poštu primalac adrese. */
  emailEnabled: boolean;
  mailProviderName: string | null;
  /** Gde taj servis čuva podatke; `null` kada nema pošte ili server to ne kaže. */
  mailDataLocation: 'EU' | 'US' | null;
}
