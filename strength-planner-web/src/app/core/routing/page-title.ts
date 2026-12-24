import { inject, Injectable } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';

export const APP_NAME = 'Strength Planner';

/**
 * Naslov strane: „Istorija · Strength Planner“. Bez njega se svi ekrani isto zovu u istoriji pregledača i među
 * karticama, a čitač ekrana pri prelasku ne kaže gde se stiglo. Ruta bez naslova vraća ime aplikacije; podrazumevana
 * strategija bi ostavila naslov prethodnog ekrana.
 */
@Injectable({ providedIn: 'root' })
export class PageTitle extends TitleStrategy {
  private readonly title = inject(Title);

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const page = this.buildTitle(snapshot);
    this.title.setTitle(page ? `${page} · ${APP_NAME}` : APP_NAME);
  }
}
