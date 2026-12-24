import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { WakeLockService } from '../../core/wake-lock.service';
import { chooseFromMenu, expandCard, menuLabels } from './card-menu.testing';
import { RestTimerService } from './rest-timer.service';
import { WorkoutSession } from './workout-session';

/**
 * Ekran treninga drži ekran telefona upaljenim dok trening traje. Sam servis je pokriven u
 * `wake-lock.service.spec.ts`; ovde je ono što je u ekranu: kad se traži, kad se otpušta, i oznaka.
 * Bez ovih provera brisanje `effect`-a ili obrnut uslov ostavljaju sve testove zelenim, a telefon
 * ostaje bez zaključavanja (ili ga drži posle izlaska sa ekrana).
 */
describe('WorkoutSession: ekran koji se ne gasi', () => {
  let fixture: ComponentFixture<WorkoutSession>;
  let http: HttpTestingController;
  let wakeLock: { hold: ReturnType<typeof vi.fn>; release: ReturnType<typeof vi.fn>; active: ReturnType<typeof signal<boolean>> };

  function dto(status: string) {
    return {
      id: 's1',
      weekNumber: 1,
      isDeload: false,
      isAutoDeload: false,
      dayLabel: 'Day A',
      status,
      exercisePlans: [],
    };
  }

  beforeEach(() => {
    wakeLock = {
      hold: vi.fn(async () => undefined),
      release: vi.fn(async () => undefined),
      active: signal(false),
    };

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: WakeLockService, useValue: wakeLock },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function open(status: string): void {
    fixture = TestBed.createComponent(WorkoutSession);
    fixture.detectChanges();
    http.expectOne((request) => request.method === 'GET' && request.url.includes('/sessions/')).flush(dto(status));
    fixture.detectChanges();
    TestBed.tick();
  }

  function text(): string {
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  it('trening u toku traži da se ekran ne gasi', () => {
    open('InProgress');

    expect(wakeLock.hold).toHaveBeenCalled();
  });

  it('trening koji još nije počeo, završen ili preskočen ne drži ekran', () => {
    for (const status of ['Planned', 'Completed', 'Skipped']) {
      wakeLock.hold.mockClear();
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        providers: [
          provideHttpClient(),
          provideHttpClientTesting(),
          provideRouter([]),
          { provide: WakeLockService, useValue: wakeLock },
        ],
      });
      http = TestBed.inject(HttpTestingController);

      open(status);

      expect(wakeLock.hold, status).not.toHaveBeenCalled();
      http.verify();
    }
  });

  it('završetak treninga otpušta ekran', () => {
    open('InProgress');
    expect(wakeLock.hold).toHaveBeenCalled();
    wakeLock.release.mockClear();

    (fixture.componentInstance as unknown as { complete(): void }).complete();
    http
      .expectOne((request) => request.method === 'POST' && request.url.endsWith('/complete'))
      .flush({ sessionId: 's1', status: 'Completed', exercises: [], volumeAdjustments: [] });
    // Posle završetka se čita prozor ispravke.
    http.expectOne((request) => request.method === 'GET' && request.url.includes('/sessions/')).flush(dto('Completed'));
    TestBed.tick();

    expect(wakeLock.release).toHaveBeenCalled();
  });

  it('izlazak sa ekrana otpušta ekran', () => {
    open('InProgress');
    wakeLock.release.mockClear();

    fixture.destroy();

    expect(wakeLock.release).toHaveBeenCalledTimes(1);
  });

  it('oznaka se prikazuje samo dok se ekran stvarno drži', () => {
    open('InProgress');

    expect(text()).not.toContain('Ekran ostaje upaljen');

    wakeLock.active.set(true);
    expect(text()).toContain('Ekran ostaje upaljen dok traje trening');

    wakeLock.active.set(false);
    expect(text()).not.toContain('Ekran ostaje upaljen');
  });
});

/**
 * Pomagala na ekranu treninga: pauza između serija, ploče za šipku i zagrevanje. Same računice su u
 * svojim datotekama; ovde se proverava da ih ekran zaista poziva, i kad ih ne sme: pauza koja
 * krene dok se ispravlja završen trening, ili zagrevanje posle prve radne serije, ne bi pokvarila
 * nijedan test računice.
 */
describe('WorkoutSession: pomagala', () => {
  let fixture: ComponentFixture<WorkoutSession>;
  let http: HttpTestingController;
  let restTimer: RestTimerService;

  const wakeLock = {
    hold: vi.fn(async () => undefined),
    release: vi.fn(async () => undefined),
    active: signal(false),
  };

  function plan(overrides: Record<string, unknown> = {}) {
    return {
      id: 'p1',
      exerciseId: 'e1',
      exerciseName: 'Bench Press',
      order: 1,
      targetSets: 3,
      prescribedSets: 3,
      repRangeMin: 5,
      repRangeMax: 8,
      targetRir: 2,
      targetWeightKg: 100,
      weightStepKg: 2.5,
      equipment: 'Barbell',
      exerciseType: 'Compound',
      isBodyweight: false,
      bodyweightLoadKg: 0,
      setLogs: [],
      ...overrides,
    };
  }

  function session(status: string, plans: unknown[], extra: Record<string, unknown> = {}) {
    return {
      id: 's1',
      weekNumber: 1,
      isDeload: false,
      isAutoDeload: false,
      dayLabel: 'Day A',
      status,
      exercisePlans: plans,
      ...extra,
    };
  }

  function open(dto: object, expandFirst = true): void {
    fixture = TestBed.createComponent(WorkoutSession);
    fixture.detectChanges();
    http.expectOne((request) => request.method === 'GET' && request.url.includes('/sessions/')).flush(dto);
    fixture.detectChanges();
    TestBed.tick();
    // Ovi testovi gledaju sadržaj prve kartice, i na završenom treningu, gde su kartice skupljene: bez
    // ovoga bi „ne piše ploče na završenom treningu“ prolazilo i kad bi ih pisao.
    if (expandFirst && (fixture.nativeElement as HTMLElement).querySelector('app-exercise-card')) {
      expandCard(fixture, 0);
    }
  }

  function text(): string {
    fixture.detectChanges();
    return ((fixture.nativeElement as HTMLElement).textContent ?? '').replace(/\s+/g, ' ');
  }

  async function saveSet(planDto: ReturnType<typeof plan>): Promise<void> {
    (fixture.componentInstance as unknown as { submitSet(p: unknown): void }).submitSet(planDto);
    const sent = http.expectOne(
      (request) => request.method === 'POST' && request.url.endsWith('/exercise-plans/p1/sets'),
    );
    // Server vraća seriju pod id-em koji je telefon izabrao.
    sent.flush({
        id: sent.request.body.id,
        exercisePlanId: 'p1',
        setNumber: 1,
        weightKg: 100,
        reps: 5,
        rir: 2,
        isFailure: false,
        bodyweightLoadKg: 0,
        performedAt: new Date().toISOString(),
      });
    // Potvrda se obrađuje posle odgovora.
    await new Promise<void>((resolve) => setTimeout(resolve, 0));
  }

  beforeEach(() => {
    wakeLock.hold.mockClear();
    wakeLock.release.mockClear();
    // Serije čekaju na telefonu pod nalogom iz tokena.
    localStorage.clear();
    localStorage.setItem('strength-planner.token', `h.${btoa(JSON.stringify({ sub: 'lifter' }))}.s`);

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: WakeLockService, useValue: wakeLock },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    restTimer = TestBed.inject(RestTimerService);
  });

  afterEach(() => {
    restTimer.stop();
    http.verify();
  });

  describe('pauza između serija', () => {
    it('počinje kad se sačuva serija na treningu u toku', async () => {
      const bench = plan();
      open(session('InProgress', [bench]));
      expect(restTimer.running()).toBe(false);
      expect(text()).not.toContain('Pauza između serija');

      await saveSet(bench);

      expect(restTimer.running()).toBe(true);
      expect(text()).toContain('0:00');
    });

    it('ne počinje dok se ispravlja završen trening', async () => {
      const bench = plan();
      open(
        session('Completed', [bench], {
          correction: { canCorrect: true, mode: 'Recalculate', revisionPending: true },
        }),
      );

      await saveSet(bench);

      expect(restTimer.running()).toBe(false);
    });

    it('prestaje kad se trening završi', async () => {
      const bench = plan();
      open(session('InProgress', [bench]));
      await saveSet(bench);
      expect(restTimer.running()).toBe(true);

      (fixture.componentInstance as unknown as { complete(): void }).complete();
      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/complete'))
        .flush({ sessionId: 's1', status: 'Completed', exercises: [], volumeAdjustments: [] });
      http
        .expectOne((request) => request.method === 'GET' && request.url.includes('/sessions/'))
        .flush(session('Completed', [bench]));
      TestBed.tick();

      expect(restTimer.running()).toBe(false);
    });

    it('prestaje kad se napusti ekran', async () => {
      const bench = plan();
      open(session('InProgress', [bench]));
      await saveSet(bench);
      expect(restTimer.running()).toBe(true);

      fixture.destroy();

      expect(restTimer.running()).toBe(false);
    });
  });

  /**
   * G1: obrisano polje ponavljanja je `Number('') = 0`, granica ga je dizala na 1, i dodir na „Dodaj
   * seriju“ upisivao je seriju od jednog ponavljanja, koja je ulazila u predlog sledeće težine.
   * Test ide kroz polje na ekranu, jer je i vezivanje polja deo kvara.
   */
  describe('polje ponavljanja', () => {
    function repsField(): HTMLInputElement {
      fixture.detectChanges();
      return (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('.reps__input')!;
    }

    function commit(field: HTMLInputElement, value: string): void {
      field.value = value;
      field.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    }

    it('obrisano polje zadržava prethodni broj i ne upisuje seriju od jednog ponavljanja', () => {
      const bench = plan();
      open(session('InProgress', [bench]));
      const field = repsField();
      const before = field.value;
      expect(Number(before)).toBeGreaterThan(1);

      commit(field, '');
      expect(field.value).toBe(before);

      (fixture.componentInstance as unknown as { submitSet(p: unknown): void }).submitSet(bench);
      const sent = http.expectOne(
        (request) => request.method === 'POST' && request.url.endsWith('/exercise-plans/p1/sets'),
      );
      expect(sent.request.body.reps).toBe(Number(before));
    });

    it('broj iznad granice se svodi i vraća u polje i kad je model već na granici', () => {
      const bench = plan();
      open(session('InProgress', [bench]));
      const field = repsField();

      commit(field, '150');
      expect(field.value).toBe('100');

      commit(field, '300');
      expect(field.value).toBe('100');
    });
  });

  /** G3 i G7: izlaz iz treninga započetog greškom, prazan završetak i drugi trening u toku. */
  describe('početak i kraj', () => {
    function button(text: string): HTMLButtonElement | undefined {
      fixture.detectChanges();
      return [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('button')].find(
        (candidate) => candidate.textContent?.includes(text),
      );
    }

    it('nudi „Otkaži početak“ dok nema serija i vraća trening na plan', () => {
      open(session('InProgress', [plan()]));
      expect(text()).toContain('beleži kao preskočen');

      button('Otkaži početak')!.click();
      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/cancel-start'))
        .flush(session('Planned', [plan()]));

      expect(button('Započni trening')).toBeTruthy();
      expect(button('Otkaži početak')).toBeUndefined();
    });

    it('ne nudi „Otkaži početak“ kad je upisana ijedna serija', () => {
      const logged = {
        id: 'set-0', exercisePlanId: 'p1', setNumber: 1, weightKg: 100, reps: 5, rir: 2,
        isFailure: false, bodyweightLoadKg: 0, performedAt: new Date().toISOString(),
      };
      open(session('InProgress', [plan({ setLogs: [logged] })]));

      expect(button('Otkaži početak')).toBeUndefined();
      expect(text()).not.toContain('beleži kao preskočen');
    });

    /** Izveštaj o testiranju: „Nisi uradio Barbell Curl i Face Pull. Završi ipak?“ */
    it('pita pre završetka kad cele vežbe nisu odrađene, i završava tek na „Završi ipak“', () => {
      const logged = {
        id: 'set-0', exercisePlanId: 'p1', setNumber: 1, weightKg: 100, reps: 5, rir: 2,
        isFailure: false, bodyweightLoadKg: 0, performedAt: new Date().toISOString(),
      };
      open(session('InProgress', [
        plan({ setLogs: [logged] }),
        plan({ id: 'p2', exerciseId: 'e2', exerciseName: 'Barbell Curl' }),
        plan({ id: 'p3', exerciseId: 'e3', exerciseName: 'Face Pull' }),
      ]));
      const isComplete = (request: { method: string; url: string }) =>
        request.method === 'POST' && request.url.endsWith('/complete');

      button('Završi trening')!.click();
      expect(text()).toContain('Nisi uradio Barbell Curl i Face Pull. Završi ipak?');
      http.expectNone(isComplete);

      button('Nastavi trening')!.click();
      expect(text()).not.toContain('Nisi uradio');
      http.expectNone(isComplete);

      button('Završi trening')!.click();
      button('Završi ipak')!.click();
      http.expectOne(isComplete).flush({ sessionId: 's1', status: 'Completed', exercises: [], volumeAdjustments: [] });
      http.match(() => true).forEach((request) => request.flush(session('Completed', [plan()])));
    });

    describe('pitanje pre završetka (pregled)', () => {
      const logged = (planId: string) => ({
        id: `set-${planId}`, exercisePlanId: planId, setNumber: 1, weightKg: 100, reps: 5, rir: 2,
        isFailure: false, bodyweightLoadKg: 0, performedAt: new Date().toISOString(),
      });
      type Screen = { onBlockEdited(result: unknown, message: string): void; submitSet(p: unknown): void };
      const screen = () => fixture.componentInstance as unknown as Screen;
      const curl = () => plan({ id: 'p2', exerciseId: 'e2', exerciseName: 'Barbell Curl' });

      it('kad više nema neodrađenih vežbi, pitanje se zaboravlja i ne vraća se samo', () => {
        open(session('InProgress', [plan({ setLogs: [logged('p1')] }), curl()]));
        button('Završi trening')!.click();
        expect(text()).toContain('Nisi uradio Barbell Curl');

        screen().onBlockEdited(session('InProgress', [plan({ setLogs: [logged('p1')] }), plan({ ...curl(), setLogs: [logged('p2')] })]), 'x');
        expect(text()).not.toContain('Nisi uradio');

        // Nova vežba bez serija ne sme da vrati pitanje bez novog dodira na „Završi trening“.
        screen().onBlockEdited(
          session('InProgress', [
            plan({ setLogs: [logged('p1')] }),
            plan({ ...curl(), setLogs: [logged('p2')] }),
            plan({ id: 'p3', exerciseId: 'e3', exerciseName: 'Face Pull' }),
          ]),
          'x',
        );
        expect(text()).not.toContain('Nisi uradio');
        expect(button('Završi trening')).toBeTruthy();
      });

      it('fokus ide na pitanje, a posle „Nastavi trening“ nazad na dugme za završetak', async () => {
        open(session('InProgress', [plan({ setLogs: [logged('p1')] }), curl()]));

        button('Završi trening')!.click();
        fixture.detectChanges();
        await fixture.whenStable();
        expect(document.activeElement?.id).toBe('finish-check-title');

        button('Nastavi trening')!.click();
        fixture.detectChanges();
        await fixture.whenStable();
        expect(document.activeElement).toBe(button('Završi trening'));
      });

      it('„Završi ipak“ čeka seriju koja još nije poslata, i kaže to', () => {
        const face = plan({ id: 'p3', exerciseId: 'e3', exerciseName: 'Face Pull' });
        open(session('InProgress', [plan({ setLogs: [logged('p1')] }), curl(), face]));
        button('Završi trening')!.click();

        screen().submitSet(curl());
        const pending = http.expectOne((request) => request.method === 'POST' && request.url.endsWith('/exercise-plans/p2/sets'));

        expect(text()).toContain('Nisi uradio Face Pull');
        const finish = button('Čeka slanje serija: 1');
        expect(finish?.disabled).toBe(true);
        pending.error(new ProgressEvent('error'), { status: 0 });
      });
    });

    it('bez neodrađenih vežbi završava odmah, bez pitanja', () => {
      const logged = {
        id: 'set-0', exercisePlanId: 'p1', setNumber: 1, weightKg: 100, reps: 5, rir: 2,
        isFailure: false, bodyweightLoadKg: 0, performedAt: new Date().toISOString(),
      };
      open(session('InProgress', [plan({ setLogs: [logged] })]));

      button('Završi trening')!.click();

      expect(text()).not.toContain('Nisi uradio');
      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/complete'))
        .flush({ sessionId: 's1', status: 'Completed', exercises: [], volumeAdjustments: [] });
      http.match(() => true).forEach((request) => request.flush(session('Completed', [plan()])));
    });

    it('trening završen bez serija prikazuje kao preskočen, bez rezimea', () => {
      open(session('InProgress', [plan()]));

      (fixture.componentInstance as unknown as { complete(): void }).complete();
      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/complete'))
        .flush({ sessionId: 's1', status: 'Skipped', exercises: [], volumeAdjustments: [] });

      expect(text()).toContain('Ovaj trening je preskočen');
      expect(text()).not.toContain('Trening završen');
    });

    function activePlan(otherStatus: string) {
      return {
        id: 'm1', name: 'Blok', goal: 'Hypertrophy', startDate: '2026-12-14', durationWeeks: 2, isActive: true,
        weeks: [
          { id: 'w1', weekNumber: 1, isDeload: false, sessions: [{ id: 's0', status: otherStatus, dayLabel: 'Day B', exercisePlans: [] }] },
          { id: 'w2', weekNumber: 2, isDeload: false, sessions: [{ id: 's1', status: 'Planned', dayLabel: 'Day A', exercisePlans: [] }] },
        ],
      };
    }

    it('trening u deload nedelji kaže šta je deload, a običan ne', () => {
      open(session('Planned', [plan()], { isDeload: true }));
      expect(text()).toContain('Deload je lakša nedelja');

      open(session('Planned', [plan()]));
      expect(text()).not.toContain('Deload je lakša nedelja');
    });

    it('pita pre početka kad u bloku već traje drugi trening', () => {
      open(session('Planned', [plan()]));
      expect((fixture.nativeElement as HTMLElement).querySelector('h1')!.textContent).toBe('Dan A');

      button('Započni trening')!.click();
      http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush(activePlan('InProgress'));

      http.expectNone((request) => request.url.endsWith('/start'));
      expect(text()).toContain('Trening „Dan B, nedelja 1“ je već u toku');

      button('Započni i ovaj')!.click();
      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/start'))
        .flush(session('InProgress', [plan()]));
    });

    /** Prelaz je običan; da ekran bude nov za drugi trening, stara se SessionRouteReuseStrategy. */
    it('„Nastavi započeti“ otvara započeti trening, a „Ne sada“ samo zatvara pitanje', () => {
      const toSession = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      open(session('Planned', [plan()]));

      button('Započni trening')!.click();
      http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush(activePlan('InProgress'));
      button('Ne sada')!.click();
      expect(text()).not.toContain('je već u toku');
      expect(button('Započni trening')).toBeTruthy();

      button('Započni trening')!.click();
      http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush(activePlan('InProgress'));
      button('Nastavi započeti')!.click();

      expect(toSession).toHaveBeenCalledWith(['/session', 's0']);
      http.expectNone((request) => request.url.endsWith('/start'));
    });

    it('zatvara unos serija dok se početak otkazuje', () => {
      open(session('InProgress', [plan()]));
      expect(button('Dodaj seriju')?.disabled).toBe(false);

      button('Otkaži početak')!.click();

      expect(button('Dodaj seriju')?.disabled ?? true).toBe(true);
      http
        .expectOne((request) => request.url.endsWith('/cancel-start'))
        .flush(session('Planned', [plan()]));
    });

    it('ne nudi ocenu umora dok nema nijedne serije', () => {
      open(session('InProgress', [plan()]));

      expect(text()).not.toContain('Kako se osećaš posle treninga');
    });

    it('počinje bez pitanja kad ništa drugo ne traje', () => {
      open(session('Planned', [plan()]));

      button('Započni trening')!.click();
      http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush(activePlan('Completed'));

      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/start'))
        .flush(session('InProgress', [plan()]));
    });
  });

  describe('pauza i izmena serije, i serija koja nije sačuvana', () => {
    it('izmena već sačuvane serije ne počinje novu pauzu', () => {
      const logged = {
        id: 'set-0',
        exercisePlanId: 'p1',
        setNumber: 1,
        weightKg: 100,
        reps: 5,
        rir: 2,
        isFailure: false,
        bodyweightLoadKg: 0,
        performedAt: new Date().toISOString(),
      };
      const bench = plan({ setLogs: [logged] });
      open(session('InProgress', [bench]));
      expect(restTimer.running()).toBe(false);

      const screen = fixture.componentInstance as unknown as {
        editSet(plan: unknown, set: typeof logged): void;
        submitSet(p: unknown): void;
      };
      screen.editSet(bench, logged);
      screen.submitSet(bench);
      http
        .expectOne((request) => request.method === 'PUT' && request.url.endsWith('/sets/set-0'))
        .flush({ ...logged, reps: 6 });

      expect(restTimer.running()).toBe(false);
    });

    it('serija koja ne stigne do servera ostaje na ekranu i čeka, a pauza teče', async () => {
      const bench = plan();
      open(session('InProgress', [bench]));

      (fixture.componentInstance as unknown as { submitSet(p: unknown): void }).submitSet(bench);
      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/exercise-plans/p1/sets'))
        .error(new ProgressEvent('error'), { status: 0 });
      await new Promise<void>((resolve) => setTimeout(resolve, 0));

      expect(restTimer.running()).toBe(true);
      expect(text()).toContain('100 kg × 5');
      expect(text()).toContain('Čeka slanje');
      const finish = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.cta--finish')!;
      expect(finish.disabled).toBe(true);
      expect(finish.textContent).toContain('Čeka slanje serija: 1');
    });

    it('trening se ne završava dok serija čeka', async () => {
      const bench = plan();
      open(session('InProgress', [bench]));
      const screen = fixture.componentInstance as unknown as { submitSet(p: unknown): void; complete(): void };
      screen.submitSet(bench);
      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/exercise-plans/p1/sets'))
        .error(new ProgressEvent('error'), { status: 0 });
      await new Promise<void>((resolve) => setTimeout(resolve, 0));

      screen.complete();

      // Umesto završetka se pokušava slanje.
      http.expectNone((request) => request.url.endsWith('/complete'));
      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/exercise-plans/p1/sets'))
        .error(new ProgressEvent('error'), { status: 0 });
    });

    it('dva dodira zaredom upisuju jednu seriju', () => {
      const bench = plan();
      open(session('InProgress', [bench]));
      const screen = fixture.componentInstance as unknown as { submitSet(p: unknown): void };

      screen.submitSet(bench);
      screen.submitSet(bench);

      http.expectOne((request) => request.method === 'POST' && request.url.endsWith('/exercise-plans/p1/sets'));
      expect(text().match(/100 kg × 5/g)).toHaveLength(1);
    });
  });

  describe('serije koje čekaju, uz ispravku i brisanje', () => {
    const settle = () => new Promise<void>((resolve) => setTimeout(resolve, 0));
    const isAdd = (request: { method: string; url: string }) =>
      request.method === 'POST' && request.url.endsWith('/exercise-plans/p1/sets');
    type Screen = {
      submitSet(p: unknown): void;
      editSet(plan: unknown, set: unknown): void;
      deleteSet(planId: string, set: unknown): void;
      finishCorrection(): void;
      correcting(): boolean;
      startCorrection(): void;
      session(): { exercisePlans: { setLogs: { id: string; reps: number }[] }[] };
    };
    const screen = () => fixture.componentInstance as unknown as Screen;
    const logs = () => screen().session().exercisePlans[0].setLogs;
    const answer = (body: Record<string, unknown>) => ({
      exercisePlanId: 'p1', setNumber: 2, weightKg: 100, reps: 5, rir: 2, isFailure: false,
      bodyweightLoadKg: 0, performedAt: new Date().toISOString(), ...body,
    });
    const stored = answer({ id: 'set-a', setNumber: 1, reps: 7 });
    const finished = (extra: Record<string, unknown> = {}) =>
      session('Completed', [plan({ setLogs: [stored] })], {
        correction: { canCorrect: true, mode: 'Recalculate', revisionPending: false },
        ...extra,
      });

    async function logWithoutConnection(planDto: ReturnType<typeof plan>): Promise<void> {
      screen().submitSet(planDto);
      http.expectOne(isAdd).error(new ProgressEvent('error'), { status: 0 });
      await settle();
    }

    /**
     * Pregled #180: ostali testovi zovu metode ekrana, pa nijedan ne bi primetio da veza kartice sa
     * ekranom (`draftChange`, `submitted`, `editRequested`, `editCancelled`, `deleteRequested`) pukne.
     * Ovaj ide kroz dugmad kartice.
     */
    it('serija se upisuje, menja i briše kroz dugmad kartice', async () => {
      open(session('InProgress', [plan()]));
      const root = fixture.nativeElement as HTMLElement;
      const button = (text: string): HTMLButtonElement =>
        [...root.querySelectorAll('button')].find((candidate) => candidate.textContent?.trim() === text)!;
      const byLabel = (label: string): HTMLButtonElement =>
        root.querySelector(`button[aria-label="${label}"]`) as HTMLButtonElement;

      byLabel('Povećaj opterećenje za 2,5 kg').click();
      byLabel('Više ponavljanja').click();
      button('3').click();
      fixture.detectChanges();
      button('Dodaj seriju').click();
      const sent = http.expectOne(isAdd);
      expect(sent.request.body).toEqual(
        expect.objectContaining({ weightKg: 102.5, reps: 6, rir: 3, isFailure: false }),
      );
      sent.flush(answer({ id: sent.request.body.id, setNumber: 1, weightKg: 102.5, reps: 6, rir: 3 }));
      await settle();
      fixture.detectChanges();

      byLabel('Izmeni seriju').click();
      fixture.detectChanges();
      expect(button('Sačuvaj izmenu')).toBeDefined();
      button('Otkaži').click();
      fixture.detectChanges();
      expect(button('Dodaj seriju')).toBeDefined();

      byLabel('Izmeni seriju').click();
      fixture.detectChanges();
      byLabel('Manje ponavljanja').click();
      fixture.detectChanges();
      button('Sačuvaj izmenu').click();
      const update = http.expectOne((request) => request.method === 'PUT');
      expect(update.request.body).toEqual(expect.objectContaining({ reps: 5 }));
      update.flush(answer({ id: sent.request.body.id, setNumber: 1, weightKg: 102.5, reps: 5, rir: 3 }));
      fixture.detectChanges();

      byLabel('Obriši seriju').click();
      http.expectOne((request) => request.method === 'DELETE' && request.url.endsWith(sent.request.body.id)).flush(null);
      fixture.detectChanges();
      expect(logs()).toHaveLength(0);
    });

    it('serija ispravke koja stigne kad ispravka nije otvorena ostavlja je da se sačuva', async () => {
      open(finished());
      screen().startCorrection();
      await logWithoutConnection(plan());
      (fixture.componentInstance as unknown as { correcting: { set(v: boolean): void } }).correcting.set(false);

      window.dispatchEvent(new Event('online'));
      const sent = http.expectOne(isAdd);
      sent.flush(answer({ id: sent.request.body.id }));
      await settle();

      expect(screen().correcting()).toBe(true);
      screen().finishCorrection();
      http.expectOne((request) => request.url.endsWith('/revise')).error(new ProgressEvent('error'), { status: 0 });
      http.expectOne((request) => request.method === 'GET').flush(finished());
    });

    it('trening sa serijom koja čeka ispravku otvara u ispravci i odmah pokušava slanje', async () => {
      open(finished());
      screen().startCorrection();
      await logWithoutConnection(plan());
      fixture.destroy();

      open(finished());

      expect(screen().correcting()).toBe(true);
      http.expectOne(isAdd).error(new ProgressEvent('error'), { status: 0 });
    });

    it('dva dodira na čuvanje izmene serije koja čeka ne upisuju novu seriju', async () => {
      const bench = plan();
      open(session('InProgress', [bench]));
      const clock = vi.spyOn(Date, 'now').mockReturnValue(1_000_000);
      await logWithoutConnection(bench);
      clock.mockReturnValue(1_060_000);

      screen().editSet(bench, logs()[0]);
      screen().submitSet(bench);
      screen().submitSet(bench);

      expect(logs()).toHaveLength(1);
      http.expectOne(isAdd).error(new ProgressEvent('error'), { status: 0 });
      clock.mockRestore();
    });

    it('neuspelo brisanje vraća samo tu seriju, a ne briše onu potvrđenu u međuvremenu', async () => {
      const bench = plan({ setLogs: [stored] });
      open(session('InProgress', [bench]));

      screen().deleteSet('p1', stored);
      const deletion = http.expectOne((request) => request.method === 'DELETE');
      screen().submitSet(bench);
      const sent = http.expectOne(isAdd);
      sent.flush(answer({ id: sent.request.body.id }));
      await settle();

      deletion.error(new ProgressEvent('error'), { status: 0 });

      expect(logs().map((set) => set.id)).toEqual(['set-a', sent.request.body.id]);
    });
  });

  describe('beleške', () => {
    function notesShown(): string[] {
      fixture.detectChanges();
      return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('.note__text')).map(
        (element) => element.textContent ?? '',
      );
    }

    function addButton(label: string): HTMLButtonElement {
      const found = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button')).find((button) =>
        (button.textContent ?? '').includes(label),
      );
      if (!found) {
        throw new Error(`Nema dugmeta „${label}"`);
      }
      return found;
    }

    it('beleška uz trening i beleška uz vežbu se prikazuju svaka na svom mestu', () => {
      open(
        session(
          'InProgress',
          [
            plan({ exerciseNote: 'Sedište 4, pin 7' }),
            plan({ id: 'p2', exerciseId: 'e2', exerciseName: 'Row', exerciseNote: null }),
          ],
          { note: 'Težak dan' },
        ),
      );

      // Jedna beleška uz trening, jedna uz prvu vežbu; meni prve nudi izmenu, a druge, bez beleške, dodavanje.
      expect(notesShown()).toEqual(['Težak dan', 'Sedište 4, pin 7']);
      expect(menuLabels(fixture, 0).some((label) => label.includes('Izmeni belešku'))).toBe(true);
      expect(menuLabels(fixture, 1).some((label) => label.includes('Dodaj belešku'))).toBe(true);
    });

    it('nudi dodavanje beleške u svakom statusu treninga, i na završenom i na preskočenom', () => {
      for (const status of ['Planned', 'InProgress', 'Completed', 'Skipped']) {
        TestBed.resetTestingModule();
        TestBed.configureTestingModule({
          providers: [
            provideHttpClient(),
            provideHttpClientTesting(),
            provideRouter([]),
            { provide: WakeLockService, useValue: wakeLock },
          ],
        });
        http = TestBed.inject(HttpTestingController);
        restTimer = TestBed.inject(RestTimerService);

        open(session(status, [plan()]));

        expect(text(), status).toContain('Dodaj belešku o treningu');
        http.verify();
      }
    });

    it('beleška uz trening ide treningu, a čuvanje ne učitava trening ponovo', () => {
      open(session('InProgress', [plan()]));
      addButton('Dodaj belešku o treningu').click();
      fixture.detectChanges();

      const field = (fixture.nativeElement as HTMLElement).querySelector('textarea')!;
      field.value = 'Spavao 5h';
      field.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      addButton('Sačuvaj').click();

      http
        .expectOne((request) => request.method === 'PUT' && request.url.endsWith('/sessions/s1/note'))
        .flush({ note: 'Spavao 5h' });

      expect(notesShown()).toEqual(['Spavao 5h']);
      // Bez ponovnog učitavanja treninga: beleška nije podatak o treningu, pa se ništa ne preračunava.
      http.expectNone((request) => request.method === 'GET');
    });

    it('beleška uz vežbu ide vežbi, ne planu', () => {
      open(session('InProgress', [plan({ exerciseId: 'e-77' })]));
      chooseFromMenu(fixture, 0, 'Dodaj belešku');

      const field = (fixture.nativeElement as HTMLElement).querySelector('textarea')!;
      field.value = 'Sedište 4';
      field.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      addButton('Sačuvaj').click();

      http
        .expectOne((request) => request.method === 'PUT' && request.url.endsWith('/exercises/e-77/note'))
        .flush({ note: 'Sedište 4' });
    });
  });

  describe('ploče', () => {
    it('piše ploče za vežbu sa šipkom, po težini koja se unosi', () => {
      open(session('InProgress', [plan()]));

      expect(text()).toContain('Po strani (šipka 20 kg): 25 + 15.');
    });

    it('piše ih i dok se trening tek sprema, da se šipka može pripremiti', () => {
      open(session('Planned', [plan()]));

      expect(text()).toContain('Po strani (šipka 20 kg): 25 + 15.');
    });

    it('ne piše ih na završenom ni na preskočenom treningu, ni dok se ispravlja', () => {
      for (const status of ['Completed', 'Skipped']) {
        TestBed.resetTestingModule();
        TestBed.configureTestingModule({
          providers: [
            provideHttpClient(),
            provideHttpClientTesting(),
            provideRouter([]),
            { provide: WakeLockService, useValue: wakeLock },
          ],
        });
        http = TestBed.inject(HttpTestingController);
        restTimer = TestBed.inject(RestTimerService);

        open(
          session(status, [plan()], {
            correction: { canCorrect: true, mode: 'Recalculate', revisionPending: true },
          }),
        );

        expect(text(), status).not.toContain('Po strani');
        http.verify();
      }
    });

    it('ne piše ih za pregib ni skull crusher, koji su „Barbell" ali se rade lakom šipkom', () => {
      open(
        session('InProgress', [
          plan({ id: 'p2', exerciseName: 'Barbell Curl', exerciseType: 'Isolation', targetWeightKg: 25 }),
        ]),
      );

      expect(text()).not.toContain('Po strani');
    });

    it('ne piše ih kad server ne pošalje tip vežbe', () => {
      open(session('InProgress', [plan({ exerciseType: undefined })]));

      expect(text()).not.toContain('Po strani');
    });

    it('ne piše ih za bučicu ni za mašinu', () => {
      open(
        session('InProgress', [
          plan({ id: 'p2', exerciseName: 'Curl', equipment: 'Dumbbell', weightStepKg: 2 }),
          plan({ id: 'p3', exerciseName: 'Leg Press', equipment: 'Machine' }),
        ]),
      );

      expect(text()).not.toContain('Po strani');
      // I mašina, čija je kartica skupljena dok se ne otvori (pregled #184).
      expandCard(fixture, 1);
      expect(text()).toContain('Leg Press');
      expect((fixture.nativeElement as HTMLElement).querySelectorAll('app-weight-stepper').length).toBe(1);
      expect(text()).not.toContain('Po strani');
    });
  });

  describe('zagrevanje', () => {
    it('predlaže se pre prve radne serije, na treningu u toku', () => {
      open(session('InProgress', [plan()]));

      expect(text()).toContain('Zagrevanje');
      expect(text()).toContain('40 kg × 5 · 60 kg × 3 · 80 kg × 1');
    });

    it('ne predlaže se pre početka treninga ni posle završetka', () => {
      open(session('Planned', [plan()]));
      expect(text()).not.toContain('Zagrevanje');
    });

    it('ne predlaže se na završenom ni na preskočenom treningu, ni uz vežbu bez serija', () => {
      for (const status of ['Completed', 'Skipped']) {
        TestBed.resetTestingModule();
        TestBed.configureTestingModule({
          providers: [
            provideHttpClient(),
            provideHttpClientTesting(),
            provideRouter([]),
            { provide: WakeLockService, useValue: wakeLock },
          ],
        });
        http = TestBed.inject(HttpTestingController);
        restTimer = TestBed.inject(RestTimerService);

        open(session(status, [plan()]));

        expect(text(), status).not.toContain('Zagrevanje');
        http.verify();
      }
    });

    it('nestaje kad je prva radna serija sačuvana', async () => {
      const bench = plan();
      open(session('InProgress', [bench]));
      expect(text()).toContain('Zagrevanje');

      await saveSet(bench);

      expect(text()).not.toContain('Zagrevanje');
    });

    it('ne predlaže se za izolaciju sa šipkom (pregib, skull crusher)', () => {
      open(
        session('InProgress', [
          plan({ exerciseName: 'Barbell Curl', exerciseType: 'Isolation', targetWeightKg: 50 }),
        ]),
      );

      expect(text()).not.toContain('Zagrevanje');
    });

    it('ne predlaže se za vežbu bez šipke', () => {
      open(session('InProgress', [plan({ equipment: 'Dumbbell', weightStepKg: 2 })]));

      expect(text()).not.toContain('Zagrevanje');
    });
  });

  /**
   * Izveštaj o testiranju: trening sa šest vežbi bio je preko šest ekrana na telefonu. Otvorena je samo
   * tekuća vežba (`current-exercise.ts`), a ostale su red sa nazivom i serijama.
   */
  it('serija vežbe na vreme se šalje, ispravlja i pokazuje u sekundama', async () => {
    const plank = plan({
      exerciseName: 'Plank', exerciseType: 'Timed', equipment: 'Bodyweight', targetWeightKg: null,
      repRangeMin: 0, repRangeMax: 0, targetRir: 0, secondsMin: 30, secondsMax: 60,
    });
    open(session('InProgress', [plank]));
    const root = fixture.nativeElement as HTMLElement;
    root.querySelector<HTMLButtonElement>('[aria-label="Duže trajanje"]')!.click();
    fixture.detectChanges();
    root.querySelector<HTMLButtonElement>('.entry__add')!.click();

    const sent = http.expectOne((request) => request.method === 'POST' && request.url.endsWith('/exercise-plans/p1/sets'));
    expect(sent.request.body).toMatchObject({ weightKg: 0, reps: 0, seconds: 35, rir: 0, isFailure: false });
    const stored = {
      id: sent.request.body.id, exercisePlanId: 'p1', setNumber: 1, weightKg: 0, reps: 0, seconds: 35, rir: 0,
      isFailure: false, bodyweightLoadKg: 0, performedAt: '2026-12-23T10:00:00Z',
    };
    sent.flush(stored);
    await fixture.whenStable();
    expect(text()).toContain('35 s');

    root.querySelector<HTMLButtonElement>('[aria-label="Izmeni seriju"]')!.click();
    fixture.detectChanges();
    root.querySelector<HTMLButtonElement>('[aria-label="Kraće trajanje"]')!.click();
    fixture.detectChanges();
    root.querySelector<HTMLButtonElement>('.entry__add')!.click();
    const edited = http.expectOne((request) => request.method === 'PUT' && request.url.endsWith(`/sets/${stored.id}`));
    expect(edited.request.body).toMatchObject({ reps: 0, seconds: 30 });
    edited.flush({ ...stored, seconds: 30 });
  });

  /**
   * Stara verzija aplikacije je mogla da pošalje seriju planka u ponavljanjima, a server je odbija. Ispravka mora da
   * krene u jedinici plana, inače bi server odbio i nju i svaku sledeću seriju na kartici.
   */
  it('serija zatečena u ponavljanjima ispravlja se u sekunde', () => {
    const old = {
      id: 'set-0', exercisePlanId: 'p1', setNumber: 1, weightKg: 0, reps: 45, rir: 2, isFailure: false, bodyweightLoadKg: 0,
      performedAt: '2026-12-23T10:00:00Z',
    };
    open(session('InProgress', [plan({
      exerciseType: 'Timed', targetWeightKg: null, repRangeMin: 0, repRangeMax: 0, targetRir: 0, secondsMin: 30, secondsMax: 60,
      setLogs: [old],
    })]));
    const root = fixture.nativeElement as HTMLElement;
    root.querySelector<HTMLButtonElement>('[aria-label="Izmeni seriju"]')!.click();
    fixture.detectChanges();
    const field = root.querySelector<HTMLInputElement>('.reps__input')!;
    expect(field.value).toBe('30');
    field.value = '45';
    field.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    root.querySelector<HTMLButtonElement>('.entry__add')!.click();

    const sent = http.expectOne((request) => request.method === 'PUT' && request.url.endsWith('/sets/set-0'));
    expect(sent.request.body).toMatchObject({ reps: 0, seconds: 45, rir: 0, isFailure: false });
    sent.flush({ ...old, reps: 0, seconds: 45, rir: 0 });
  });

  it('u bloku održavanja izdržaj nema savet za napredak', () => {
    const plank = plan({ exerciseType: 'Timed', repRangeMin: 0, repRangeMax: 0, targetRir: 0, secondsMin: 30, secondsMax: 60 });
    open(session('InProgress', [plank], { asksForMore: true }));
    expect(text()).toContain('Napreduj kroz trajanje');

    open(session('InProgress', [plank], { asksForMore: false }));
    expect(text()).not.toContain('Napreduj kroz trajanje');
  });

  describe('sažete kartice', () => {
    const exercise = (id: string, exerciseName: string, extra: Record<string, unknown> = {}) =>
      plan({ id, exerciseId: `e-${id}`, exerciseName, targetSets: 1, prescribedSets: 1, ...extra });
    const logged = (planId: string, id = `${planId}-s1`) => ({
      id,
      exercisePlanId: planId,
      setNumber: 1,
      weightKg: 100,
      reps: 5,
      rir: 2,
      isFailure: false,
      bodyweightLoadKg: 0,
      performedAt: '2026-12-18T10:00:00Z',
    });

    function expanded(): string[] {
      fixture.detectChanges();
      return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('.card__toggle')).map(
        (toggle) => toggle.getAttribute('aria-expanded') ?? '',
      );
    }

    function card(index: number): HTMLElement {
      fixture.detectChanges();
      return (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('app-exercise-card')[index];
    }

    it('otvorena je samo tekuća vežba; ostale su red sa propisom', () => {
      open(session('InProgress', [exercise('p1', 'Bench Press'), exercise('p2', 'Row'), exercise('p3', 'Curl')]));

      expect(expanded()).toEqual(['true', 'false', 'false']);
      expect(card(1).textContent?.replace(/\s+/g, ' ')).toContain('1 × 5–8 · 100 kg');
      expect(card(1).querySelector('app-weight-stepper')).toBeNull();
    });

    it('posle poslednje propisane serije vežba se skuplja u red sa serijama i otvara se sledeća', async () => {
      const bench = exercise('p1', 'Bench Press');
      open(session('InProgress', [bench, exercise('p2', 'Row'), exercise('p3', 'Curl')]));

      await saveSet(bench);

      expect(expanded()).toEqual(['false', 'true', 'false']);
      expect(card(0).textContent?.replace(/\s+/g, ' ')).toContain('100 kg × 5');
      expect(card(0).textContent).toContain('1/1');
    });

    it('vežba otvorena rukom ostaje otvorena za seriju preko predloga', async () => {
      const bench = exercise('p1', 'Bench Press', { setLogs: [logged('p1')] });
      open(session('InProgress', [bench, exercise('p2', 'Row')]), false);
      expect(expanded()).toEqual(['false', 'true']);

      expandCard(fixture, 0);
      await saveSet(bench);

      expect(expanded()).toEqual(['true', 'false']);
    });

    it('vežba otvorena rukom posle poslednje serije vraća ekran na tekuću vežbu', async () => {
      const row = exercise('p2', 'Row');
      open(session('InProgress', [exercise('p1', 'Bench Press'), row, exercise('p3', 'Curl')]));
      expandCard(fixture, 1);

      (fixture.componentInstance as unknown as { submitSet(p: unknown): void }).submitSet(row);
      const sent = http.expectOne((request) => request.method === 'POST' && request.url.endsWith('/exercise-plans/p2/sets'));
      sent.flush({ ...logged('p2', sent.request.body.id) });
      await new Promise<void>((resolve) => setTimeout(resolve, 0));

      // Najdalja vežba sa serijama je Row, i odrađena je, pa je tekuća sledeća posle nje.
      expect(expanded()).toEqual(['false', 'false', 'true']);
    });

    it('ispravka završenog treninga ne skuplja karticu posle poslednje serije', async () => {
      const bench = plan({ targetSets: 2, setLogs: [logged('p1')] });
      open(
        session('Completed', [bench, exercise('p2', 'Row', { setLogs: [logged('p2')] })], {
          correction: { canCorrect: true, mode: 'Recalculate', revisionPending: true },
        }),
      );
      expect(expanded()).toEqual(['true', 'false']);

      await saveSet(bench);

      expect(expanded()).toEqual(['true', 'false']);
    });

    it('kartica otvorena tokom treninga ne ostaje otvorena kad se trening preskoči', () => {
      open(session('InProgress', [exercise('p1', 'Bench Press'), exercise('p2', 'Row')]));
      expandCard(fixture, 1);
      expect(expanded()).toEqual(['false', 'true']);

      (fixture.componentInstance as unknown as { skip(): void }).skip();
      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/skip'))
        .flush(session('Skipped', [exercise('p1', 'Bench Press'), exercise('p2', 'Row')]));

      expect(expanded()).toEqual(['false', 'false']);
    });

    it('izbor ne oživljava kad se trening posle otkazanog početka ponovo započne', () => {
      const plans = () => [exercise('p1', 'Bench Press'), exercise('p2', 'Row'), exercise('p3', 'Curl')];
      open(session('InProgress', plans()));
      expandCard(fixture, 2);
      const screen = fixture.componentInstance as unknown as { cancelStart(): void; startAnyway(): void };

      screen.cancelStart();
      http.expectOne((request) => request.method === 'POST' && request.url.endsWith('/cancel-start')).flush(session('Planned', plans()));
      expect(expanded()).toEqual(['true', 'false', 'false']);

      screen.startAnyway();
      http.expectOne((request) => request.method === 'POST' && request.url.endsWith('/start')).flush(session('InProgress', plans()));

      expect(expanded()).toEqual(['true', 'false', 'false']);
    });

    it('dodir na otvorenu vežbu je skuplja, i tada nijedna nije otvorena', () => {
      open(session('InProgress', [exercise('p1', 'Bench Press'), exercise('p2', 'Row')]));

      card(0).querySelector<HTMLButtonElement>('.card__toggle')!.click();

      expect(expanded()).toEqual(['false', 'false']);
    });

    it('otvaranje druge vežbe prekida izmenu serije na prvoj', () => {
      const bench = plan({ setLogs: [logged('p1')] });
      open(session('InProgress', [bench, exercise('p2', 'Row')]));
      (fixture.componentInstance as unknown as { editSet(plan: unknown, set: unknown): void }).editSet(bench, logged('p1'));
      expect(card(0).textContent).toContain('Sačuvaj izmenu');

      expandCard(fixture, 1);
      expect(expanded()).toEqual(['false', 'true']);
      expandCard(fixture, 0);

      expect(card(0).textContent).not.toContain('Sačuvaj izmenu');
      expect(card(0).textContent).toContain('Dodaj seriju');
    });

    it('otvaranje druge vežbe zatvara izbor zamene na prvoj', () => {
      open(session('Planned', [exercise('p1', 'Bench Press'), exercise('p2', 'Row')]));
      chooseFromMenu(fixture, 0, 'Zameni vežbu');
      http.expectOne((request) => request.url.endsWith('/sessions/plans/p1/alternatives')).flush([]);
      expect(card(0).querySelector('.swap')).not.toBeNull();

      expandCard(fixture, 1);
      expandCard(fixture, 0);

      expect(card(0).querySelector('.swap')).toBeNull();
    });

    it('na odrađenom i preskočenom treningu sve su skupljene, a vežba bez serija piše da nije odrađena', () => {
      for (const status of ['Completed', 'Skipped']) {
        TestBed.resetTestingModule();
        TestBed.configureTestingModule({
          providers: [
            provideHttpClient(),
            provideHttpClientTesting(),
            provideRouter([]),
            { provide: WakeLockService, useValue: wakeLock },
          ],
        });
        http = TestBed.inject(HttpTestingController);
        restTimer = TestBed.inject(RestTimerService);

        open(session(status, [exercise('p1', 'Bench Press', { setLogs: [logged('p1')] }), exercise('p2', 'Row')]), false);

        expect(expanded(), status).toEqual(['false', 'false']);
        expect(card(1).textContent, status).toContain('nije odrađeno');
        http.verify();
      }
    });
  });
});
