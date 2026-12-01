import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ExerciseService } from '../api/exercise.service';
import { OneRepMaxService } from '../api/one-rep-max.service';
import { RELOAD_APP } from './app-reload';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';
import { AuthTokenStorage } from './auth-token-storage';

/**
 * Odjava prazni keševe, ali zahtev koji je tada još u letu bi ih ponovo napunio odgovorom koji
 * pripada prethodnom nalogu. Ovi testovi drže da takav odgovor nikad ne stigne do keša.
 */
describe('zahtevi u toku kada prijava prestane', () => {
  let http: HttpTestingController;
  let auth: AuthService;
  let storage: AuthTokenStorage;

  const token = `header.${btoa(JSON.stringify({ sub: 'lifter' }))}.signature`;
  const lift = { id: 'e1', name: 'Bench Press' } as never;
  const settle = () => new Promise<void>((resolve) => setTimeout(resolve));

  beforeEach(() => {
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideRouter([{ path: 'login', children: [] }]),
        { provide: RELOAD_APP, useValue: () => undefined },
      ],
    });

    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    storage = TestBed.inject(AuthTokenStorage);
    storage.save(token, 'refresh-1');
  });

  afterEach(() => {
    try {
      http.verify();
    } finally {
      TestBed.resetTestingModule();
    }
  });

  // Otkazan zahtev se ne može dovršiti (`flush` nad njim baca), pa je `cancelled` ono što ovde zaista tvrdi:
  // da odgovor ne stigne do keša, jer zahtev više ne postoji. Provere keša ispod njega opisuju posledicu.
  it('odgovor stigao posle odjave ne puni keš vežbi', () => {
    const exercises = TestBed.inject(ExerciseService);
    let delivered = false;
    exercises.load().subscribe(() => (delivered = true));
    const pending = http.expectOne((request) => request.url.endsWith('/exercises'));

    auth.logout();
    http.expectOne((request) => request.url.endsWith('/auth/logout')).flush(null);

    expect(pending.cancelled).toBe(true);
    expect(delivered).toBe(false);
    expect(exercises.exercises()).toEqual([]);
  });

  it('odgovor stigao posle odjave ne puni keš maksimuma', () => {
    const maxes = TestBed.inject(OneRepMaxService);
    maxes.load().subscribe();
    const pending = http.expectOne((request) => request.url.endsWith('/onerepmax'));

    auth.endSession();

    expect(pending.cancelled).toBe(true);
    expect(maxes.oneRepMaxes()).toEqual([]);
  });

  it('prijava drugog naloga prekida zahteve prethodnog', () => {
    const exercises = TestBed.inject(ExerciseService);
    exercises.load().subscribe();
    const pending = http.expectOne((request) => request.url.endsWith('/exercises'));

    auth
      .login({ email: 'drugi@primer.com', password: 'lozinka-lozinka' })
      .subscribe();
    http.expectOne((request) => request.url.endsWith('/auth/login')).flush({
      userId: 'drugi',
      email: 'drugi@primer.com',
      token: `header.${btoa(JSON.stringify({ sub: 'drugi' }))}.signature`,
      expiresAt: '',
      refreshToken: 'refresh-2',
    });

    expect(pending.cancelled).toBe(true);
    expect(exercises.exercises()).toEqual([]);
  });

  it('zahtev koji sam završi prijavu dobija svoju grešku, ne tišinu', async () => {
    const exercises = TestBed.inject(ExerciseService);
    const errors: unknown[] = [];
    exercises.load().subscribe({ error: (error) => errors.push(error) });

    // Pristupni token je istekao, a server odbija i token za obnavljanje: prijava se gasi, a zahtev koji je to
    // izazvao mora da dobije grešku, ne da ostane bez ikakvog odgovora.
    http
      .expectOne((request) => request.url.endsWith('/exercises'))
      .flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle();
    http
      .expectOne((request) => request.url.endsWith('/auth/refresh'))
      .flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle();

    expect(errors.length).toBe(1);
  });

  it('ponovljen zahtev posle obnavljanja se otkazuje kada se prijava ugasi', async () => {
    const exercises = TestBed.inject(ExerciseService);
    exercises.load().subscribe();

    http
      .expectOne((request) => request.url.endsWith('/exercises'))
      .flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle();
    http.expectOne((request) => request.url.endsWith('/auth/refresh')).flush({
      userId: 'lifter',
      email: 'a@primer.com',
      token: `header.${btoa(JSON.stringify({ sub: 'lifter', issue: 2 }))}.signature`,
      expiresAt: '',
      refreshToken: 'refresh-2',
    });
    await settle();

    const repeated = http.expectOne((request) => request.url.endsWith('/exercises'));
    auth.endSession();

    expect(repeated.cancelled).toBe(true);
  });

  it('brisanje naloga isporučuje svoj odgovor, pa tek onda gasi prijavu', () => {
    const delivered: unknown[] = [];
    let completed = false;
    auth.deleteAccount({ currentPassword: 'lozinka', confirmation: 'OBRIŠI' }).subscribe({
      next: (value) => delivered.push(value),
      complete: () => (completed = true),
    });

    http
      .expectOne((request) => request.url.endsWith('/auth/delete-account'))
      .flush(null, { status: 200, statusText: 'OK' });

    expect(delivered.length).toBe(1);
    expect(completed).toBe(true);
    expect(storage.accessToken()).toBeNull();
  });

  it('odgovor koji stigne dok je prijava na snazi puni keš kao i ranije', () => {
    const exercises = TestBed.inject(ExerciseService);
    exercises.load().subscribe();

    http.expectOne((request) => request.url.endsWith('/exercises')).flush([lift]);

    expect(exercises.exercises().length).toBe(1);
  });
});
