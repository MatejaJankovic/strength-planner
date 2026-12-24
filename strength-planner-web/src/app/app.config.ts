import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, RouteReuseStrategy, TitleStrategy, withInMemoryScrolling } from '@angular/router';

import { routes } from './app.routes';
import { AuthService } from './core/auth/auth.service';
import { authInterceptor } from './core/auth/auth.interceptor';
import { IdleSignOut } from './core/auth/idle-sign-out';
import { PageTitle } from './core/routing/page-title';
import { SessionRouteReuseStrategy } from './core/routing/session-route-reuse';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // A page opens at its top. Without this it kept the scroll of the page before it: a workout opened from far
    // down the list started in the middle, with its title and "Započni trening" above the screen.
    provideRouter(routes, withInMemoryScrolling({ scrollPositionRestoration: 'enabled' })),
    { provide: RouteReuseStrategy, useClass: SessionRouteReuseStrategy },
    { provide: TitleStrategy, useExisting: PageTitle },
    provideHttpClient(withInterceptors([authInterceptor])),
    provideAppInitializer(() => {
      // An app left alone for an hour signs out before anything is shown or loaded. It runs here,
      // before the router's first navigation, so the screen that was open is not kept as the page to
      // return to after signing in again.
      inject(IdleSignOut).start();

      // Hydrate the current user from a persisted token. Fire-and-forget so a
      // slow or failing /me call never blocks the app from rendering; an invalid
      // token is cleared by the interceptor's 401 handling.
      const auth = inject(AuthService);
      if (auth.token()) {
        auth.loadMe().subscribe({ error: () => undefined });
      }
    }),
  ],
};
