/**
 * Stranice koje rade i bez prijave i na kojima istekla prijava ne sme da odvede na prijavu. Ne nose
 * okvir aplikacije (zaglavlje i donju traku).
 */
export const PUBLIC_PAGES: ReadonlyArray<string> = [
  '/privacy',
  '/forgot-password',
  '/reset-password',
  '/confirm-email',
  '/confirm-email-change',
];
