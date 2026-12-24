import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, TitleStrategy } from '@angular/router';
import { appConfig } from '../../app.config';
import { routes } from '../../app.routes';
import { PageTitle } from './page-title';

@Component({ template: '' })
class Blank {}

describe('naslov strane', () => {
  it('nosi naziv ekrana i ime aplikacije, a bez naziva samo ime', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'history', title: 'Istorija', component: Blank },
          { path: 'bez', component: Blank },
        ]),
        { provide: TitleStrategy, useExisting: PageTitle },
      ],
    });
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/history');
    expect(document.title).toBe('Istorija · Strength Planner');

    await router.navigateByUrl('/bez');
    expect(document.title).toBe('Strength Planner');
  });

  it('svaki ekran aplikacije ima svoj naslov', () => {
    const screens = routes.filter((route) => route.redirectTo === undefined);

    expect(screens.filter((route) => !route.title).map((route) => route.path)).toEqual([]);
    expect(new Set(screens.map((route) => route.title)).size).toBe(screens.length);
  });

  it('aplikacija koristi tu strategiju', () => {
    expect(appConfig.providers).toContainEqual({ provide: TitleStrategy, useExisting: PageTitle });
  });
});
