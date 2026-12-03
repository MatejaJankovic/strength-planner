import { Component, computed, inject } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatIconModule } from '@angular/material/icon';
import { filter, map, startWith } from 'rxjs';
import { PUBLIC_PAGES } from './core/auth/public-pages';
import { SetQueue } from './core/sets/set-queue.service';
import { ThemeService } from './core/theme/theme.service';
import { SyncStatus } from './shared/components/sync-status/sync-status';

@Component({
  selector: 'app-root',
  imports: [MatIconModule, RouterLink, RouterLinkActive, RouterOutlet, SyncStatus],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  private readonly router = inject(Router);

  constructor() {
    // Servis se pravi tek kad ga neko traži; tema mora da bude primenjena čim se aplikacija pokrene,
    // ne tek kad se otvori ekran sa izborom.
    inject(ThemeService);
    // Serije koje su ostale na telefonu šalju se čim se aplikacija otvori.
    inject(SetQueue).resume();
  }

  private readonly currentUrl = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects),
      startWith(this.router.url),
    ),
    { initialValue: this.router.url },
  );

  /**
   * Screens that carry their own chrome and must not get the app frame around it.
   *
   * Login and registration are standalone: a bottom nav to protected routes would be
   * pointing at screens the visitor cannot open yet. The privacy notice is read by the same
   * visitor, so it is bare as well. The 1RM screen belongs here too, but
   * only while it is the last step of registration (`?wizard=1`) — it then supplies its
   * own progress bar and continue button, and the app topbar plus a bottom nav would frame
   * a step of a flow the user has not finished. Opened from the profile the same screen is
   * an ordinary destination and keeps the frame.
   */
  protected readonly isBareRoute = computed(() => {
    const url = this.currentUrl();

    return (
      url.startsWith('/login') ||
      url.startsWith('/register') ||
      PUBLIC_PAGES.some((page) => url.startsWith(page)) ||
      (url.startsWith('/onboarding') && url.includes('wizard=1'))
    );
  });

  /**
   * Analitika je namerno izostavljena. Statistika je sada dugme na dashboardu profila
   * (`/analytics` ostaje kao ruta i radi, samo mu je ovo jedini ulaz) — traka na dnu nosi
   * samo ono što se otvara svaki dan.
   */
  protected readonly navItems = [
    { label: 'Trening', icon: 'fitness_center', route: '/workout' },
    { label: 'Plan', icon: 'calendar_month', route: '/plan' },
    { label: 'Profil', icon: 'person', route: '/profile' },
  ];

  /**
   * Vezano za dužinu navItems umesto da app.scss drži svoj broj kolona — ta dva su se već
   * jednom razišla (Analitika kao peta stavka u četvorokolonoj traci gurala je Profil u
   * drugi red).
   */
  protected readonly bottomNavColumns = `repeat(${this.navItems.length}, minmax(0, 1fr))`;
}
