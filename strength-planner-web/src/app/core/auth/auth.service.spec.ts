import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { authInterceptor } from './auth.interceptor';
import { SetQueue } from '../sets/set-queue.service';
import { AuthService } from './auth.service';
import { AuthTokenStorage } from './auth-token-storage';
import { ExerciseService } from '../api/exercise.service';
import { MacrocycleService } from '../api/macrocycle.service';
import { MesocycleService } from '../api/mesocycle.service';
import { OneRepMaxService } from '../api/one-rep-max.service';

/**
 * Servisi koji keširaju korisničke podatke žive na nivou cele aplikacije, pa promena
 * identiteta bez osvežavanja stranice ostavlja podatke prethodnog korisnika u memoriji.
 *
 * Ovo je već jednom promaklo: `OneRepMaxService` nije imao `reset()`, pa su na deljenom
 * računaru maksimumi prethodnog korisnika ostajali vidljivi sledećem.
 */
describe('AuthService — čišćenje keševa pri promeni identiteta', () => {
  let auth: AuthService;
  let http: HttpTestingController;
  let exercises: ExerciseService;
  let mesocycles: MesocycleService;
  let macrocycles: MacrocycleService;
  let oneRepMaxes: OneRepMaxService;

  beforeEach(() => {
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        // logout() preusmerava na /login; bez te rute router baca neuhvaćeno odbijanje.
        provideRouter([{ path: 'login', children: [] }]),
      ],
    });

    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
    exercises = TestBed.inject(ExerciseService);
    mesocycles = TestBed.inject(MesocycleService);
    macrocycles = TestBed.inject(MacrocycleService);
    oneRepMaxes = TestBed.inject(OneRepMaxService);
  });

  afterEach(() => http.verify());

  /** Puni svaki keš nečim prepoznatljivim. Vežbe i slika idu kroz pravi HTTP put. */
  function fillCaches(): void {
    exercises.load().subscribe();
    http.expectOne((request) => request.url.endsWith('/exercises')).flush([
      { id: 'e1', name: 'Tajna vežba' },
    ]);

    // Slika profila je isto korisnički keš: `blob:` URL ostaje upotrebljiv dok se ne
    // poništi, pa bi bez čišćenja lice prethodnog korisnika stajalo na profilu narednog.
    auth.loadAvatar().subscribe();
    http.expectOne((request) => request.url.endsWith('/auth/avatar')).flush(
      new Blob([new Uint8Array([0xff, 0xd8, 0xff, 0xe0])], { type: 'image/jpeg' }),
    );

    setSignal(mesocycles, 'activeSignal', { id: 'm1', name: 'Tajni plan' });
    setSignal(macrocycles, 'activeSignal', { id: 'p1', name: 'Tajni dugoročni plan' });
    setSignal(oneRepMaxes, 'oneRepMaxesSignal', [{ exerciseId: 'e1', valueKg: 200 }]);
  }

  function readCaches(): unknown[] {
    return [
      exercises.exercises(),
      mesocycles.active(),
      macrocycles.active(),
      oneRepMaxes.oneRepMaxes(),
      auth.avatarUrl(),
    ];
  }

  function isEmpty(value: unknown): boolean {
    return value === null || (Array.isArray(value) && value.length === 0);
  }

  function expectAllCachesEmpty(when: string): void {
    readCaches().forEach((value, index) =>
      expect(isEmpty(value), `keš ${index} nije ispražnjen ${when}`).toBe(true),
    );
  }

  it('odjava prazni SVE keševe korisnika', () => {
    fillCaches();
    readCaches().forEach((value, index) =>
      expect(isEmpty(value), `keš ${index} nije napunjen pre provere`).toBe(false),
    );

    auth.logout();

    expectAllCachesEmpty('pri odjavi');
  });

  /**
   * `ExerciseService.reset()` radi dve stvari: prazni signal i pušta keširani
   * `shareReplay(1)` zahtev. Provera samo signala je propuštala drugu — bez nje bi
   * sledeći korisnik dobio spisak vežbi prethodnog iz replay-a, bez ijednog HTTP poziva.
   */
  it('odjava pušta i keširani zahtev za vežbama, ne samo signal', () => {
    fillCaches();

    auth.logout();

    exercises.load().subscribe();
    http.expectOne((request) => request.url.endsWith('/exercises')).flush([]);
  });

  it('odjava briše oba tokena iz localStorage i javlja serveru koja prijava se gasi', () => {
    TestBed.inject(AuthTokenStorage).save('token-prethodnog-korisnika', 'obnavljanje-prethodnog');
    expect(localStorage.getItem('strength-planner.token')).not.toBeNull();

    auth.logout();

    // Uređaj je odjavljen i pre nego što server odgovori.
    expect(localStorage.getItem('strength-planner.token')).toBeNull();
    expect(localStorage.getItem('strength-planner.refresh-token')).toBeNull();
    expect(auth.currentUser()).toBeNull();
    const request = http.expectOne((candidate) => candidate.url.endsWith('/auth/logout'));
    expect(request.request.body).toEqual({ refreshToken: 'obnavljanje-prethodnog' });
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  /** Token sa `sub` claim-om, onakav kakav server izdaje po obliku. */
  function tokenFor(account: string, issue: number): string {
    return `header.${btoa(JSON.stringify({ sub: account, issue }))}.signature`;
  }

  function changePassword(): TestRequest {
    auth.changePassword({ currentPassword: 'a', newPassword: 'b' }).subscribe();
    return http.expectOne((request) => request.url.endsWith('/auth/change-password'));
  }

  function answer(request: TestRequest): void {
    request.flush({
      userId: 'u1',
      email: 'prvi@primer.com',
      token: tokenFor('u1', 2),
      expiresAt: '',
      refreshToken: 'posle-promene',
    });
  }

  /** Server je ugasio sve prijave, pa bez novog para ovaj uređaj ostaje bez ičega. */
  it('promena lozinke čuva oba nova tokena', () => {
    TestBed.inject(AuthTokenStorage).save(tokenFor('u1', 1), 'pre-promene');

    answer(changePassword());

    expect(localStorage.getItem('strength-planner.token')).toBe(tokenFor('u1', 2));
    expect(localStorage.getItem('strength-planner.refresh-token')).toBe('posle-promene');
  });

  it('odgovor na promenu lozinke posle odjave ne prijavljuje ponovo', () => {
    TestBed.inject(AuthTokenStorage).save(tokenFor('u1', 1), 'pre-promene');
    const pending = changePassword();

    auth.logout();
    http.expectOne((request) => request.url.endsWith('/auth/logout')).flush(null);
    answer(pending);

    expect(localStorage.getItem('strength-planner.token')).toBeNull();
    expect(localStorage.getItem('strength-planner.refresh-token')).toBeNull();
  });

  it('odgovor na promenu lozinke ne pregazi prijavu drugog naloga', () => {
    TestBed.inject(AuthTokenStorage).save(tokenFor('u1', 1), 'pre-promene');
    const pending = changePassword();

    TestBed.inject(AuthTokenStorage).save(tokenFor('u2', 1), 'drugi-nalog');
    answer(pending);

    expect(localStorage.getItem('strength-planner.refresh-token')).toBe('drugi-nalog');
  });

  /**
   * Ide kroz pravi `login()`, a ne kroz internu metodu — inače test ne bi primetio da je
   * neko iz prijave izostavio čišćenje keševa.
   */
  it('prijava novog korisnika prazni keševe prethodnog', () => {
    fillCaches();

    auth.login({ email: 'drugi@primer.com', password: 'DovoljnoDugaLozinka1' }).subscribe();
    http.expectOne((request) => request.url.endsWith('/auth/login')).flush({
      userId: 'u2',
      email: 'drugi@primer.com',
      token: 'novi-token',
      expiresAt: new Date().toISOString(),
      refreshToken: 'novo-obnavljanje',
    });

    expectAllCachesEmpty('pri prijavi');
    expect(localStorage.getItem('strength-planner.token')).toBe('novi-token');
    expect(localStorage.getItem('strength-planner.refresh-token')).toBe('novo-obnavljanje');
  });

  it('registracija takođe prazni keševe prethodnog korisnika', () => {
    fillCaches();

    auth
      .register({
        email: 'treci@primer.com',
        password: 'DovoljnoDugaLozinka1',
        displayName: 'Treći',
        age: 30,
        bodyweightKg: 80,
        experienceLevel: 1,
        privacyConsent: true,
      })
      .subscribe();
    http.expectOne((request) => request.url.endsWith('/auth/register')).flush({
      userId: 'u3',
      email: 'treci@primer.com',
      token: 'token-trojke',
      expiresAt: new Date().toISOString(),
      refreshToken: 'obnavljanje-trojke',
    });

    expectAllCachesEmpty('pri registraciji');
  });

  /**
   * Slika je peti keš vezan za korisnika, i prvi koji nije samo signal u memoriji: dok
   * `blob:` URL nije poništen, pregledač i dalje isporučuje sadržaj sa te adrese.
   *
   * Komentar uz `resetUserCaches` traži da svaki nov korisnički keš bude naveden i ovde.
   * Ovaj test je taj upis.
   */
  it('odjava poništava blob URL slike, ne samo referencu na njega', () => {
    const revoked: string[] = [];
    const originalRevoke = URL.revokeObjectURL;
    URL.revokeObjectURL = (url: string) => {
      revoked.push(url);
      originalRevoke.call(URL, url);
    };

    try {
      fillCaches();
      const url = auth.avatarUrl();
      expect(url, 'slika nije napunjena pre provere').not.toBeNull();

      auth.logout();

      expect(auth.avatarUrl()).toBeNull();
      expect(revoked, 'blob URL nije poništen, samo je referenca obrisana').toContain(url!);
    } finally {
      URL.revokeObjectURL = originalRevoke;
    }
  });

  it('otpremanje nove slike pušta prethodni blob, da se ne gomilaju u memoriji', () => {
    const revoked: string[] = [];
    const originalRevoke = URL.revokeObjectURL;
    URL.revokeObjectURL = (url: string) => {
      revoked.push(url);
      originalRevoke.call(URL, url);
    };

    try {
      auth.loadAvatar().subscribe();
      http.expectOne((request) => request.url.endsWith('/auth/avatar')).flush(
        new Blob([new Uint8Array([0xff, 0xd8, 0xff, 0xe0])], { type: 'image/jpeg' }),
      );
      const first = auth.avatarUrl()!;

      // Otpremanje je jedini put kojim slika na serveru postaje druga, pa je i jedini koji
      // sme da natera nov zahtev.
      auth.uploadAvatar(new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'nova.png')).subscribe();
      http
        .expectOne((candidate) => candidate.url.endsWith('/auth/avatar') && candidate.method === 'PUT')
        .flush({ id: 'u1', email: 'ja@primer.com', hasAvatar: true });

      auth.loadAvatar().subscribe();
      http
        .expectOne((candidate) => candidate.url.endsWith('/auth/avatar') && candidate.method === 'GET')
        .flush(new Blob([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], { type: 'image/png' }));

      expect(revoked).toContain(first);
      expect(auth.avatarUrl()).not.toBe(first);
    } finally {
      URL.revokeObjectURL = originalRevoke;
    }
  });

  /**
   * API na sve odgovore šalje `Cache-Control: no-store`, pa keš pregledača ne pomaže:
   * profil → izmena → profil bila su tri preuzimanja slike do dva megabajta.
   */
  it('drugo čitanje slike ne šalje nov zahtev', () => {
    auth.loadAvatar().subscribe();
    http.expectOne((request) => request.url.endsWith('/auth/avatar')).flush(
      new Blob([new Uint8Array([0xff, 0xd8, 0xff, 0xe0])], { type: 'image/jpeg' }),
    );
    const first = auth.avatarUrl();

    let second: string | null = 'nije pozvano';
    auth.loadAvatar().subscribe((url) => (second = url));

    // Nema drugog zahteva - `afterEach` sa `http.verify()` pada ako se pošalje.
    expect(second).toBe(first);
  });

  it('nalog bez slike se ne pita dva puta', () => {
    // "Nema sliku" je isto tako odgovor: bez pamćenja te činjenice svaki ekran bi ponovo
    // dobijao 404.
    auth.loadAvatar().subscribe();
    http
      .expectOne((request) => request.url.endsWith('/auth/avatar'))
      .flush(null, { status: 404, statusText: 'Not Found' });

    expect(auth.avatarUrl()).toBeNull();

    let second: string | null | undefined;
    auth.loadAvatar().subscribe((url) => (second = url));

    expect(second).toBeNull();
  });

  it('404 posle prethodno dohvaćene slike gasi prikaz', () => {
    // Slika obrisana u drugom tabu: bez čišćenja na 404 ostajala je stara na ekranu, jer
    // je greška prolazila do pozivaoca i mapiranje se nije izvršilo.
    auth.loadAvatar().subscribe();
    http.expectOne((request) => request.url.endsWith('/auth/avatar')).flush(
      new Blob([new Uint8Array([0xff, 0xd8, 0xff, 0xe0])], { type: 'image/jpeg' }),
    );
    expect(auth.avatarUrl()).not.toBeNull();

    // Otpremanje poništava keš, pa naredno čitanje ponovo pita server.
    auth.uploadAvatar(new File([new Uint8Array([0xff, 0xd8, 0xff])], 'x.jpg')).subscribe();
    http
      .expectOne((candidate) => candidate.url.endsWith('/auth/avatar') && candidate.method === 'PUT')
      .flush({ id: 'u1', email: 'ja@primer.com', hasAvatar: true });

    auth.loadAvatar().subscribe();
    http
      .expectOne((candidate) => candidate.url.endsWith('/auth/avatar') && candidate.method === 'GET')
      .flush(null, { status: 404, statusText: 'Not Found' });

    expect(auth.avatarUrl()).toBeNull();
  });

  it('otpremanje slike ide kao multipart, ne kao base64 u JSON-u', () => {
    auth.uploadAvatar(new File([new Uint8Array([0xff, 0xd8, 0xff])], 'lice.jpg')).subscribe();

    const request = http.expectOne(
      (candidate) => candidate.url.endsWith('/auth/avatar') && candidate.method === 'PUT',
    );

    expect(request.request.body).toBeInstanceOf(FormData);
    request.flush({ id: 'u1', email: 'ja@primer.com', hasAvatar: true });
  });
});

/** Upisuje u privatni signal servisa bez pravog HTTP poziva. */
function setSignal(service: object, field: string, value: unknown): void {
  const signal = (service as Record<string, { set(next: unknown): void }>)[field];
  signal.set(value);
}

describe('AuthService — kraj prijave i javna stranica', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
  });

  function endSessionAt(path: string) {
    vi.spyOn(TestBed.inject(Location), 'path').mockReturnValue(path);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    TestBed.inject(AuthService).endSession();

    return navigate;
  }

  it('sa ekrana iza prijave vodi na prijavu', () => {
    expect(endSessionAt('/workout')).toHaveBeenCalledWith(['/login']);
  });

  it.each(['/privacy', '/forgot-password', '/reset-password', '/confirm-email', '/confirm-email-change'])(
    'javnu stranicu %s ne napušta',
    (path) => {
      expect(endSessionAt(path)).not.toHaveBeenCalled();
    },
  );

  function tokenOf(userId: string): string {
    return `x.${btoa(JSON.stringify({ sub: userId }))}.y`;
  }

  it.each([
    ['0f8fad5b-d9cb-469f-a165-708867cd0b4e', null],
    ['11111111-1111-1111-1111-111111111111', 'ostaje'],
  ])('nova lozinka odjavljuje ovaj uređaj samo ako je nalog %s isti', (signedIn, expected) => {
    localStorage.setItem('strength-planner.token', tokenOf(signedIn));
    localStorage.setItem('strength-planner.refresh-token', 'r');
    vi.spyOn(TestBed.inject(Location), 'path').mockReturnValue('/reset-password');
    const http = TestBed.inject(HttpTestingController);

    TestBed.inject(AuthService)
      .resetPassword({ userId: '0f8fad5bd9cb469fa165708867cd0b4e', token: 't', newPassword: 'p' })
      .subscribe();
    http.expectOne((request) => request.url.endsWith('/auth/reset-password')).flush(null);

    expect(localStorage.getItem('strength-planner.token') === null).toBe(expected === null);
  });

  // Isti razlog kao kod nove lozinke: server pri potvrdi nove adrese odjavljuje sve uređaje.
  it.each([
    ['0f8fad5b-d9cb-469f-a165-708867cd0b4e', null],
    ['11111111-1111-1111-1111-111111111111', 'ostaje'],
  ])('potvrda nove adrese odjavljuje ovaj uređaj samo ako je nalog %s isti', (signedIn, expected) => {
    localStorage.setItem('strength-planner.token', tokenOf(signedIn));
    localStorage.setItem('strength-planner.refresh-token', 'r');
    vi.spyOn(TestBed.inject(Location), 'path').mockReturnValue('/confirm-email-change');
    const http = TestBed.inject(HttpTestingController);

    TestBed.inject(AuthService)
      .confirmEmailChange({ userId: '0f8fad5bd9cb469fa165708867cd0b4e', token: 't', password: 'p' })
      .subscribe();
    http
      .expectOne((request) => request.url.endsWith('/auth/confirm-email-change'))
      .flush({ email: 'nova@primer.com' });

    expect(localStorage.getItem('strength-planner.token') === null).toBe(expected === null);
  });
});

/**
 * Potvrda nove adrese se otvara tamo gde korisnik možda nije prijavljen, a promena i otkazivanje
 * rade nad prijavljenim nalogom: prva ne sme da nosi token ni da pokreće obnavljanje, druge dve moraju.
 */
describe('AuthService — adresa naloga i presretač', () => {
  let http: HttpTestingController;
  let auth: AuthService;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    localStorage.setItem('strength-planner.token', 'a.' + btoa(JSON.stringify({ sub: 'u1' })) + '.b');
    localStorage.setItem('strength-planner.refresh-token', 'r');
    TestBed.inject(AuthTokenStorage).sync();
  });

  afterEach(() => http.verify());

  it('potvrda nove adrese ide bez tokena', () => {
    auth.confirmEmailChange({ userId: 'u', token: 't', password: 'p' }).subscribe({ error: () => undefined });

    const request = http.expectOne((candidate) => candidate.url.endsWith('/auth/confirm-email-change'));
    expect(request.request.headers.has('Authorization')).toBe(false);
    // 400 je odgovor sa porukom, ne razlog za obnavljanje prijave.
    request.flush({ errors: ['x'] }, { status: 400, statusText: 'Bad Request' });
  });

  it.each(['/auth/change-email', '/auth/cancel-email-change'])('%s nosi token', (path) => {
    const call =
      path === '/auth/change-email'
        ? auth.changeEmail({ newEmail: 'nova@primer.com', currentPassword: 'p' })
        : auth.cancelEmailChange();
    call.subscribe();

    const request = http.expectOne((candidate) => candidate.url.endsWith(path));
    expect(request.request.headers.get('Authorization')).toMatch(/^Bearer /);
    request.flush(null, { status: 202, statusText: 'Accepted' });
    http.expectOne((candidate) => candidate.url.endsWith('/auth/me')).flush({ id: 'u1', email: 'e' });
  });
});

/** Serije koje čekaju slanje žive na telefonu: istek prijave ih ne sme odneti, a brisanje naloga mora. */
describe('AuthService — serije koje čekaju slanje', () => {
  const key = 'strength-planner.set-queue.u1.a';

  beforeEach(() => {
    localStorage.clear();
    localStorage.setItem('strength-planner.token', `x.${btoa(JSON.stringify({ sub: 'u1' }))}.y`);
    localStorage.setItem(key, JSON.stringify({ id: 'a', planId: 'p1', userId: 'u1', status: 'rejected', order: 1 }));
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([{ path: 'login', children: [] }])],
    });
  });

  it('kraj prijave ih ostavlja na telefonu, a iz memorije sklanja', () => {
    const queue = TestBed.inject(SetQueue);
    queue.resume();
    expect(queue.items()).toHaveLength(1);

    TestBed.inject(AuthService).endSession();

    expect(queue.items()).toEqual([]);
    expect(localStorage.getItem(key)).not.toBeNull();
  });

  it('brisanje naloga ih briše', () => {
    const http = TestBed.inject(HttpTestingController);

    TestBed.inject(AuthService).deleteAccount({ currentPassword: 'p', confirmation: 'OBRIŠI' }).subscribe();
    http.expectOne((request) => request.url.endsWith('/auth/delete-account')).flush(null);

    expect(localStorage.getItem(key)).toBeNull();
  });
});
