import { Location } from '@angular/common';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, provideRouter, Router } from '@angular/router';
import { Type } from '@angular/core';
import { BehaviorSubject } from 'rxjs';
import { ConfirmEmail } from './confirm-email';
import { ForgotPassword } from './forgot-password';
import { parseMailLink } from './mail-link';
import { ResetPassword } from './reset-password';

/** Ekrani koji se otvaraju iz poruke, i onaj koji poruku traži. */
describe('Ekrani za poštu', () => {
  const FRAGMENT = 'uid=0f8fad5bd9cb469fa165708867cd0b4e&token=abc-DEF_123';

  let fragment: BehaviorSubject<string | null>;
  let http: HttpTestingController;
  let replaced: string[];

  beforeEach(() => {
    localStorage.clear();
    fragment = new BehaviorSubject<string | null>(FRAGMENT);

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { fragment, snapshot: {} } },
      ],
    });

    http = TestBed.inject(HttpTestingController);
    replaced = [];
    vi.spyOn(TestBed.inject(Location), 'replaceState').mockImplementation((path: string) => {
      replaced.push(path);
    });
  });

  afterEach(() => http.verify());

  function open<T>(component: Type<T>): ComponentFixture<T> {
    const fixture = TestBed.createComponent(component);
    fixture.detectChanges();
    return fixture;
  }

  function text(fixture: ComponentFixture<unknown>): string {
    return (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  }

  function type(fixture: ComponentFixture<unknown>, selector: string, value: string): void {
    const field: HTMLInputElement = fixture.nativeElement.querySelector(selector);
    field.value = value;
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function press(fixture: ComponentFixture<unknown>, selector = '.auth__submit'): void {
    (fixture.nativeElement.querySelector(selector) as HTMLButtonElement).click();
    fixture.detectChanges();
  }

  function post(path: string) {
    return http.expectOne((request) => request.method === 'POST' && request.url.endsWith(path));
  }

  it('iz dela posle # čita obe vrednosti, a bez jedne ništa', () => {
    expect(parseMailLink(FRAGMENT)).toEqual({
      userId: '0f8fad5bd9cb469fa165708867cd0b4e',
      token: 'abc-DEF_123',
    });
    expect(parseMailLink('uid=abc')).toBeNull();
    expect(parseMailLink('token=abc')).toBeNull();
    expect(parseMailLink(null)).toBeNull();
  });

  it('token odmah nestaje iz adrese', () => {
    open(ResetPassword);

    expect(replaced).toEqual(['/reset-password']);
  });

  it('nova lozinka se šalje sa vrednostima iz linka', () => {
    const fixture = open(ResetPassword);
    type(fixture, '#rp-new', 'nova-duga-lozinka');
    type(fixture, '#rp-confirm', 'nova-duga-lozinka');
    press(fixture);

    const request = post('/auth/reset-password');
    expect(request.request.body).toEqual({
      userId: '0f8fad5bd9cb469fa165708867cd0b4e',
      token: 'abc-DEF_123',
      newPassword: 'nova-duga-lozinka',
    });
    request.flush(null);
    fixture.detectChanges();

    expect(text(fixture)).toContain('Lozinka je promenjena');
  });

  it('različite lozinke se ne šalju', () => {
    const fixture = open(ResetPassword);
    type(fixture, '#rp-new', 'nova-duga-lozinka');
    type(fixture, '#rp-confirm', 'druga-duga-lozinka');
    press(fixture);

    expect(text(fixture)).toContain('Lozinke se ne poklapaju');
  });

  it('nova lozinka od samih razmaka se ne šalje', () => {
    const fixture = open(ResetPassword);
    type(fixture, '#rp-new', ' '.repeat(12));
    type(fixture, '#rp-confirm', ' '.repeat(12));
    press(fixture);

    expect(text(fixture)).toContain('Unesi lozinku.');
  });

  it('odbijen link prikazuje poruku servera', () => {
    const fixture = open(ResetPassword);
    type(fixture, '#rp-new', 'nova-duga-lozinka');
    type(fixture, '#rp-confirm', 'nova-duga-lozinka');
    press(fixture);

    post('/auth/reset-password').flush(
      { errors: ['Link nije ispravan ili je istekao. Zatraži novu poruku.'] },
      { status: 400, statusText: 'Bad Request' },
    );
    fixture.detectChanges();

    expect(text(fixture)).toContain('Link nije ispravan ili je istekao');
  });

  it('drugi link u istoj kartici zamenjuje prvi', () => {
    const fixture = open(ResetPassword);
    fragment.next('uid=11111111111111111111111111111111&token=drugi');
    type(fixture, '#rp-new', 'nova-duga-lozinka');
    type(fixture, '#rp-confirm', 'nova-duga-lozinka');
    press(fixture);

    const request = post('/auth/reset-password');
    expect(request.request.body.token).toBe('drugi');
    request.flush(null);
  });

  it('bez vrednosti iz linka nema forme', () => {
    fragment.next(null);

    const fixture = open(ResetPassword);

    expect(fixture.nativeElement.querySelector('form')).toBeNull();
    expect(text(fixture)).toContain('Otvori ga ponovo');
  });

  // Programi koji pregledaju poštu otvaraju linkove, a neko je mogao da napravi nalog sa tuđom adresom:
  // bez lozinke se ništa ne potvrđuje.
  it('adresa se potvrđuje tek lozinkom, pa se prijavljuje i vodi na unos maksimuma', () => {
    const fixture = open(ConfirmEmail);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    press(fixture);
    http.expectNone((request) => request.method === 'POST');

    type(fixture, '#ce-password', 'DovoljnoDugaLozinka1');
    press(fixture);
    const request = post('/auth/confirm-email');
    expect(request.request.body).toEqual({
      userId: '0f8fad5bd9cb469fa165708867cd0b4e',
      token: 'abc-DEF_123',
      password: 'DovoljnoDugaLozinka1',
    });
    request.flush({ email: 'ja@primer.com' });

    const login = post('/auth/login');
    expect(login.request.body).toEqual({ email: 'ja@primer.com', password: 'DovoljnoDugaLozinka1' });
    login.flush({ userId: 'u1', email: 'ja@primer.com', token: 't', expiresAt: '', refreshToken: 'r' });

    expect(navigate).toHaveBeenCalledWith(['/onboarding'], { queryParams: { wizard: 1 } });
  });

  it('pogrešna lozinka prikazuje poruku servera i ne prijavljuje', () => {
    const fixture = open(ConfirmEmail);
    type(fixture, '#ce-password', 'pogresna-lozinka');
    press(fixture);

    post('/auth/confirm-email').flush(
      { errors: ['Lozinka nije tačna.'] },
      { status: 400, statusText: 'Bad Request' },
    );
    fixture.detectChanges();

    expect(text(fixture)).toContain('Lozinka nije tačna');
    expect(fixture.nativeElement.querySelector('form')).not.toBeNull();
  });

  it('posle odbijene potvrde kaže kako se dobija nov link, a pre toga ne', () => {
    const fixture = open(ConfirmEmail);
    expect(text(fixture)).not.toContain('Link je istekao?');

    type(fixture, '#ce-password', 'DovoljnoDugaLozinka1');
    press(fixture);
    post('/auth/confirm-email').flush(
      { errors: ['Link nije ispravan ili je istekao. Zatraži novu poruku.'] },
      { status: 400, statusText: 'Bad Request' },
    );
    fixture.detectChanges();

    expect(text(fixture)).toContain('Link je istekao?');
    expect(text(fixture)).toContain('Pošalji link ponovo');
    expect(fixture.nativeElement.querySelector('a[href="/login"]')).not.toBeNull();
  });

  it('ako prijava posle potvrde ne uspe, ostaje ručna prijava sa unosom maksimuma', () => {
    const fixture = open(ConfirmEmail);
    type(fixture, '#ce-password', 'DovoljnoDugaLozinka1');
    press(fixture);
    post('/auth/confirm-email').flush({ email: 'ja@primer.com' });
    post('/auth/login').flush(null, { status: 429, statusText: 'Too Many Requests' });
    fixture.detectChanges();

    expect(text(fixture)).toContain('Adresa je potvrđena');
    expect(fixture.nativeElement.querySelector('a').getAttribute('href')).toBe(
      '/login?returnUrl=%2Fonboarding%3Fwizard%3D1',
    );
  });

  it('zahtev za novu lozinku šalje adresu i ne tvrdi da nalog postoji', () => {
    const fixture = open(ForgotPassword);
    type(fixture, '#fp-email', ' ja@primer.com ');
    press(fixture);

    const request = post('/auth/forgot-password');
    expect(request.request.body).toEqual({ email: 'ja@primer.com' });
    request.flush({ message: 'x' }, { status: 202, statusText: 'Accepted' });
    fixture.detectChanges();

    expect(text(fixture)).toContain('Ako za tu adresu postoji nalog');
    expect(text(fixture)).toContain('važi 1 sat');
  });

  it('previše zahteva prikazuje poruku servera', () => {
    const fixture = open(ForgotPassword);
    type(fixture, '#fp-email', 'ja@primer.com');
    press(fixture);

    post('/auth/forgot-password').flush(
      { errors: ['Previše pokušaja. Sačekaj 60 s, pa probaj ponovo.'] },
      { status: 429, statusText: 'Too Many Requests' },
    );
    fixture.detectChanges();

    expect(text(fixture)).toContain('Previše pokušaja');
  });
});
