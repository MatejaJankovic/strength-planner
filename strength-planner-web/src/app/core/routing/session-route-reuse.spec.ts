import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, RouteReuseStrategy } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { SESSION_ROUTE_PATH, SessionRouteReuseStrategy } from './session-route-reuse';

let created = 0;

@Component({ template: '' })
class SessionScreen {
  constructor() {
    created++;
  }
}

@Component({ template: '' })
class OtherScreen {
  constructor() {
    created++;
  }
}

describe('SessionRouteReuseStrategy', () => {
  beforeEach(() => {
    created = 0;
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: SESSION_ROUTE_PATH, component: SessionScreen },
          { path: 'history/:page', component: OtherScreen },
        ]),
        { provide: RouteReuseStrategy, useClass: SessionRouteReuseStrategy },
      ],
    });
  });

  it('builds the workout screen again when the workout changes, forward and back', async () => {
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/session/a');
    await harness.navigateByUrl('/session/b');
    expect(created).toBe(2);

    await harness.navigateByUrl('/session/a');
    expect(created).toBe(3);
  });

  it('keeps the screen for the same workout', async () => {
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/session/a');
    await TestBed.inject(Router).navigateByUrl('/session/a?x=1');
    expect(created).toBe(1);
  });

  it('leaves every other route to the default, which reuses on a parameter change', async () => {
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/history/1');
    await harness.navigateByUrl('/history/2');
    expect(created).toBe(1);
  });
});

describe('SessionRouteReuseStrategy in the app', () => {
  it('is the strategy the app config registers, and the workout route uses its path', async () => {
    const { appConfig } = await import('../../app.config');
    const { routes } = await import('../../app.routes');

    const registered = appConfig.providers.find(
      (provider) => (provider as { provide?: unknown }).provide === RouteReuseStrategy,
    ) as { useClass?: unknown } | undefined;

    expect(registered?.useClass).toBe(SessionRouteReuseStrategy);
    expect(routes.some((route) => route.path === SESSION_ROUTE_PATH)).toBe(true);
  });
});
