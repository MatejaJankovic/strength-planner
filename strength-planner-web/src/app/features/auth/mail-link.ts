import { Location } from '@angular/common';
import { inject, signal, Signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { MailLinkDto } from '../../core/models/auth.models';

/** Čita `#uid=...&token=...`; null kada deo posle # ne nosi oboje. */
export function parseMailLink(fragment: string | null): MailLinkDto | null {
  const values = new URLSearchParams(fragment ?? '');
  const userId = values.get('uid');
  const token = values.get('token');

  return userId && token ? { userId, token } : null;
}

/**
 * Vrednosti iz linka iz poruke, uzete iz adrese i odmah sklonjene iz nje, da ne ostanu u istoriji
 * pregledača. Posle osvežavanja stranice ih više nema, i link se otvara ponovo iz poruke.
 *
 * Prati i kasnije promene: drugi link otvoren u istoj kartici ne pravi novu komponentu. Zove se iz
 * konstruktora komponente.
 */
export function mailLinkFromAddress(page: string): Signal<MailLinkDto | null> {
  const location = inject(Location);
  const link = signal<MailLinkDto | null>(null);

  inject(ActivatedRoute)
    .fragment.pipe(takeUntilDestroyed())
    .subscribe((fragment) => {
      const parsed = parseMailLink(fragment);
      if (parsed) {
        link.set(parsed);
        location.replaceState(page);
      }
    });

  return link;
}
