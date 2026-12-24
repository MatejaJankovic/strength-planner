import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { OneRepMaxSetup } from './one-rep-max-setup';

/**
 * The 1RM screen holds numbers the lifter types before anything is saved, so what went wrong there
 * was between the field and the model: a typed test-set number the screen showed and the model did
 * not use (G4), and a typed maximum that "Nastavi na plan" dropped without a word (G6). Review of the
 * first fix found the other side of G6: saving on continue without asking stored a number the lifter
 * had erased, or one the bound had just changed, in the same tap. Everything here goes through the
 * rendered fields and buttons, because the bindings are part of each defect.
 */
describe('OneRepMaxSetup', () => {
  let fixture: ComponentFixture<OneRepMaxSetup>;
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.spyOn>;

  const catalog = [
    { id: 'squat', name: 'Back Squat', isBodyweight: false },
    { id: 'bench', name: 'Bench Press', isBodyweight: false },
    { id: 'own', name: 'Hack Squat', isBodyweight: false },
    { id: 'old', name: 'Pendulum Squat', isBodyweight: false, isArchived: true },
  ];

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [OneRepMaxSetup],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([{ path: 'plan', children: [] }])],
    });

    http = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl');
    fixture = TestBed.createComponent(OneRepMaxSetup);
    http.expectOne((request) => request.url.endsWith('/exercises')).flush(catalog);
    http.expectOne((request) => request.method === 'GET' && request.url.endsWith('/onerepmax')).flush([]);
    // Bez plana (404) ekran radi kao i sa njim, pa sve ovde prolazi tim putem.
    http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush('', { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  function page(): HTMLElement {
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  function maxField(name: string): HTMLInputElement {
    return page().querySelector<HTMLInputElement>(`input[aria-label="1RM za ${name} u kilogramima"]`)!;
  }

  function commit(field: HTMLInputElement, value: string): void {
    field.value = value;
    field.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  }

  function button(text: string): HTMLButtonElement {
    const found = [...page().querySelectorAll<HTMLButtonElement>('button')].find((candidate) =>
      candidate.textContent?.replace(/\s+/g, ' ').includes(text),
    );
    if (!found) {
      throw new Error(`No button "${text}"`);
    }
    return found;
  }

  function openTestSet(): HTMLInputElement[] {
    // First row is Back Squat: its form opens with the first "Izračunaj iz test-serije".
    button('Izračunaj iz test-serije').click();
    return [...page().querySelectorAll<HTMLInputElement>('.testset__input')];
  }

  it('does not offer an archived exercise for a new maximum', () => {
    const offered = [...page().querySelectorAll('option')].map((option) => option.textContent!.trim());

    expect(offered).toContain('Hack Squat');
    expect(offered).not.toContain('Pendulum Squat');
  });

  describe('fields', () => {
    it('writes the 12-rep cap back into the test-set field, also on a second entry over it', () => {
      const [, reps] = openTestSet();

      commit(reps, '20');
      expect(reps.value).toBe('12');

      // The model already holds 12, so Angular would not rewrite the field; it used to keep showing 30.
      commit(reps, '30');
      expect(reps.value).toBe('12');
    });

    it('writes the 500 kg bound back into the test-set weight', () => {
      const [weight] = openTestSet();

      commit(weight, '600');
      expect(weight.value).toBe('500');

      commit(weight, '900');
      expect(weight.value).toBe('500');
    });

    it('drops a typed maximum when its field is emptied, so there is nothing left to save', () => {
      const field = maxField('Back Squat');
      commit(field, '100');
      expect(field.value).toBe('100');

      commit(field, '');
      expect(field.value).toBe('');

      button('Nastavi na plan').click();
      http.expectNone((request) => request.method === 'POST');
      expect(navigate).toHaveBeenCalledWith('/plan');
    });
  });

  describe('Nastavi na plan', () => {
    it('goes straight on when nothing typed is waiting', () => {
      button('Nastavi na plan').click();

      http.expectNone((request) => request.method === 'POST');
      expect(navigate).toHaveBeenCalledWith('/plan');
    });

    it('does not save on its own: it lists what was typed, including a value the bound changed', () => {
      commit(maxField('Back Squat'), '600');

      button('Nastavi na plan').click();

      http.expectNone((request) => request.method === 'POST');
      expect(navigate).not.toHaveBeenCalled();
      expect(page().querySelector('.confirm')?.textContent).toContain('Back Squat 500 kg');
    });

    it('saves what was typed, then goes on, when asked to', () => {
      commit(maxField('Back Squat'), '142.5');
      button('Nastavi na plan').click();

      button('Sačuvaj i nastavi').click();

      const saved = http.expectOne((request) => request.method === 'POST' && request.url.endsWith('/onerepmax'));
      expect(saved.request.body).toEqual({ exerciseId: 'squat', valueKg: 142.5 });
      expect(navigate).not.toHaveBeenCalled();

      saved.flush({ id: 'r1', exerciseId: 'squat', exercise: 'Back Squat', valueKg: 142.5, source: 'Manual' });

      expect(navigate).toHaveBeenCalledWith('/plan');
    });

    it('goes on without saving when asked to', () => {
      commit(maxField('Back Squat'), '142.5');
      button('Nastavi na plan').click();

      button('Nastavi bez čuvanja').click();

      http.expectNone((request) => request.method === 'POST');
      expect(navigate).toHaveBeenCalledWith('/plan');
    });

    it('saves an open, filled-in test set too, instead of dropping it', () => {
      const [weight, reps] = openTestSet();
      commit(weight, '100');
      commit(reps, '5');
      button('Nastavi na plan').click();
      expect(page().querySelector('.confirm')?.textContent).toContain('test-serija 100 kg × 5');

      button('Sačuvaj i nastavi').click();

      const fromSet = http.expectOne((request) => request.url.endsWith('/onerepmax/from-set'));
      expect(fromSet.request.body).toEqual({ exerciseId: 'squat', weightKg: 100, reps: 5, rir: 1 });
      fromSet.flush({ id: 'r2', exerciseId: 'squat', exercise: 'Back Squat', valueKg: 116.7, source: 'Estimated' });
      expect(navigate).toHaveBeenCalledWith('/plan');
    });

    it('shows a failed save next to the buttons and stays', () => {
      commit(maxField('Back Squat'), '142.5');
      button('Nastavi na plan').click();
      button('Sačuvaj i nastavi').click();

      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/onerepmax'))
        .flush(null, { status: 503, statusText: 'Unavailable' });
      // The list is read again, since part of it may have been saved.
      http.expectOne((request) => request.method === 'GET' && request.url.endsWith('/onerepmax')).flush([]);

      expect(navigate).not.toHaveBeenCalled();
      expect(page().querySelector('.confirm .confirm__error')?.textContent).toBeTruthy();
      expect(maxField('Back Squat').value).toBe('142.5');
    });

    it('waits while a row is being saved on its own', () => {
      commit(maxField('Back Squat'), '142.5');
      button('Sačuvaj').click();

      expect(button('Nastavi na plan').disabled).toBe(true);

      http
        .expectOne((request) => request.method === 'POST' && request.url.endsWith('/onerepmax'))
        .flush({ id: 'r1', exerciseId: 'squat', exercise: 'Back Squat', valueKg: 142.5, source: 'Manual' });
      expect(button('Nastavi na plan').disabled).toBe(false);
    });
  });
});

/**
 * Izveštaj o testiranju: napomena na ekranu Trening nabroji vežbe bez maksimuma, a „Unesi maksimume“ je vodilo na pet
 * glavnih vežbi, pa su se nabrojane tražile u katalogu.
 */
describe('OneRepMaxSetup uz tekući blok', () => {
  const catalog = ['Back Squat', 'Bench Press', 'Cable Fly', 'Leg Curl'].map((name) => ({ id: name, name, isBodyweight: false }));
  const item = (name: string, isBodyweight = false) => ({ exerciseId: name, exerciseName: name, isBodyweight });
  const plan = {
    weeks: [
      { sessions: [{ exercisePlans: [item('Leg Curl'), item('Bench Press'), item('Pull-up', true)] }] },
      { sessions: [{ exercisePlans: [item('Cable Fly'), item('Leg Curl')] }] },
    ],
  };
  let fixture: ComponentFixture<OneRepMaxSetup>;
  let http: HttpTestingController;

  function open(params: Record<string, string>, exercises: object[] = catalog): void {
    TestBed.configureTestingModule({
      imports: [OneRepMaxSetup],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { queryParamMap: of(convertToParamMap(params)) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OneRepMaxSetup);
    http.expectOne((request) => request.url.endsWith('/exercises')).flush(exercises);
    http.expectOne((request) => request.url.endsWith('/onerepmax')).flush([{ id: 'r1', exerciseId: 'Bench Press', exercise: 'Bench Press', valueKg: 129.83, source: 'Estimated', recordedAt: new Date().toISOString() }]);
  }

  const names = () => {
    fixture.detectChanges();
    return [...(fixture.nativeElement as HTMLElement).querySelectorAll('.lift__name')].map((name) => name.textContent);
  };

  afterEach(() => http.verify());

  it('procena uz izmenjeno polje ima jednu decimalu, kao i u statistici', () => {
    open({ wizard: '1' });
    fixture.detectChanges();
    const field = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[aria-label="1RM za Bench Press u kilogramima"]')!;
    field.value = '140';
    field.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ')).toContain('Trenutno: 129,8 kg');
  });

  it('vežba na vreme se ne nudi: maksimum joj se ne unosi', () => {
    open({ wizard: '1' }, [...catalog, { id: 'Plank', name: 'Plank', type: 'Timed', isBodyweight: false }]);
    fixture.detectChanges();

    const offered = [...(fixture.nativeElement as HTMLElement).querySelectorAll('option')].map((option) => option.textContent!.trim());
    expect(offered).toContain('Leg Curl');
    expect(offered).not.toContain('Plank');
  });

  it('vežbe bloka bez maksimuma stoje prve, a sačuvana ostaje na svom mestu', () => {
    open({});
    http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush(plan);

    expect(names()).toEqual(['Cable Fly', 'Leg Curl', 'Back Squat', 'Bench Press']);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Prve na spisku su vežbe iz tekućeg bloka');

    const row = (fixture.nativeElement as HTMLElement).querySelectorAll('.lift')[1];
    const field = row.querySelector<HTMLInputElement>('.stepper__input')!;
    field.value = '40';
    field.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    row.querySelector<HTMLButtonElement>('.lift__save')!.click();
    http.expectOne((request) => request.method === 'POST').flush({ id: 'r2', exerciseId: 'Leg Curl', exercise: 'Leg Curl', valueKg: 40, source: 'Manual', recordedAt: new Date().toISOString() });

    expect(names()).toEqual(['Cable Fly', 'Leg Curl', 'Back Squat', 'Bench Press']);
  });

  for (const [params, label, url] of [
    [{ posle: 'trening' }, 'Nastavi na trening', '/workout'],
    [{}, 'Nastavi na plan', '/plan'],
  ] as const) {
    it(`dugme na dnu je „${label}"`, () => {
      open(params);
      http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush(plan);
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      fixture.detectChanges();
      const next = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.footer__continue')!;
      expect(next.textContent).toContain(label);
      next.click();
      expect(navigate).toHaveBeenCalledWith(url);
    });
  }

  it('u registraciji se plan ne traži', () => {
    open({ wizard: '1' });

    http.expectNone((request) => request.url.endsWith('/mesocycles/active'));
    expect(names()).toEqual(['Back Squat', 'Bench Press']);
  });
});
