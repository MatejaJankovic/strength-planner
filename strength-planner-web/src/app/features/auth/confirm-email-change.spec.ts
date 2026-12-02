import { Location } from '@angular/common';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, provideRouter, Router } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { ConfirmEmailChange } from './confirm-email-change';

/** Ekran koji se otvara linkom iz poruke poslate na novu adresu. */
describe('ConfirmEmailChange', () => {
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

  function open(): ComponentFixture<ConfirmEmailChange> {
    const fixture = TestBed.createComponent(ConfirmEmailChange);
    fixture.detectChanges();
    return fixture;
  }

  function text(fixture: ComponentFixture<unknown>): string {
    return (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  }

  function type(fixture: ComponentFixture<unknown>, value: string): void {
    const field: HTMLInputElement = fixture.nativeElement.querySelector('#cec-password');
    field.value = value;
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function press(fixture: ComponentFixture<unknown>): void {
    (fixture.nativeElement.querySelector('.auth__submit') as HTMLButtonElement).click();
    fixture.detectChanges();
  }

  function post(path: string) {
    return http.expectOne((request) => request.method === 'POST' && request.url.endsWith(path));
  }

  it('token odmah nestaje iz adrese', () => {
    open();

    expect(replaced).toEqual(['/confirm-email-change']);
  });

  it('objašnjava da je lozinka potrebna i da se svi uređaji odjavljuju', () => {
    const fixture = open();

    expect(text(fixture)).toContain('lozinku naloga');
    expect(text(fixture)).toContain('svi uređaji');
  });

  // Programi koji pregledaju poštu otvaraju linkove: bez lozinke se ništa ne potvrđuje.
  it('adresa se potvrđuje tek lozinkom, pa se prijavljuje novom adresom i vodi na profil', () => {
    const fixture = open();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    press(fixture);
    http.expectNone((request) => request.method === 'POST');

    type(fixture, 'DovoljnoDugaLozinka1');
    press(fixture);
    const request = post('/auth/confirm-email-change');
    expect(request.request.headers.has('Authorization')).toBe(false);
    expect(request.request.body).toEqual({
      userId: '0f8fad5bd9cb469fa165708867cd0b4e',
      token: 'abc-DEF_123',
      password: 'DovoljnoDugaLozinka1',
    });
    request.flush({ email: 'nova@primer.com' });

    const login = post('/auth/login');
    expect(login.request.body).toEqual({
      email: 'nova@primer.com',
      password: 'DovoljnoDugaLozinka1',
    });
    login.flush({
      userId: 'u1',
      email: 'nova@primer.com',
      token: 't',
      expiresAt: '',
      refreshToken: 'r',
    });

    // Na profil, ne na unos maksimuma: nalog nije nov.
    expect(navigate).toHaveBeenCalledWith(['/profile']);
  });

  it('pogrešna lozinka prikazuje poruku servera i ne prijavljuje', () => {
    const fixture = open();
    type(fixture, 'pogresna-lozinka');
    press(fixture);

    post('/auth/confirm-email-change').flush(
      { errors: ['Lozinka nije tačna.'] },
      { status: 400, statusText: 'Bad Request' },
    );
    fixture.detectChanges();

    expect(text(fixture)).toContain('Lozinka nije tačna');
    expect(fixture.nativeElement.querySelector('form')).not.toBeNull();
    expect(text(fixture)).toContain('Ako link više ne važi');
  });

  it('ako prijava posle potvrde ne uspe, ostaje ručna prijava', () => {
    const fixture = open();
    type(fixture, 'DovoljnoDugaLozinka1');
    press(fixture);
    post('/auth/confirm-email-change').flush({ email: 'nova@primer.com' });
    post('/auth/login').flush(null, { status: 429, statusText: 'Too Many Requests' });
    fixture.detectChanges();

    expect(text(fixture)).toContain('Adresa je promenjena');
    expect(fixture.nativeElement.querySelector('a').getAttribute('href')).toBe('/login');
  });

  it('bez vrednosti iz linka nema forme', () => {
    fragment.next(null);

    const fixture = open();

    expect(fixture.nativeElement.querySelector('form')).toBeNull();
    expect(text(fixture)).toContain('Otvori ga ponovo');
  });
});
