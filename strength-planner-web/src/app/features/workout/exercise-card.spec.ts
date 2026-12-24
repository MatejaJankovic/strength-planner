import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ExercisePlanDto, LastPerformanceDto, SetLogDto } from '../../core/models/training.models';
import { ExerciseCard } from './exercise-card';
import { SetDraft, initialDraft } from './set-draft';

/** „Prošli put“ i cilj po seriji na kartici vežbe (izveštaj o testiranju). */
describe('ExerciseCard: prošli put', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  });

  function plan(overrides: Record<string, unknown> = {}) {
    return {
      id: 'p1',
      exerciseId: 'e1',
      exerciseName: 'Bench Press',
      order: 1,
      targetSets: 4,
      prescribedSets: 4,
      repRangeMin: 8,
      repRangeMax: 12,
      targetRir: 2,
      targetWeightKg: 80,
      weightStepKg: 2.5,
      equipment: 'Barbell',
      exerciseType: 'Compound',
      isBodyweight: false,
      bodyweightLoadKg: 0,
      setLogs: [] as unknown[],
      lastPerformance: {
        performedAt: '2026-12-10T18:00:00Z',
        sets: [10, 9, 8, 8].map((reps) => ({ weightKg: 80, reps, rir: 2, isFailure: false, bodyweightLoadKg: 0 })),
        commonLoadKg: 80,
        targetReps: [10, 9, 9, 8],
      },
      ...overrides,
    };
  }

  function render(planDto: ReturnType<typeof plan>, weightKg = 80, editingId: string | null = null) {
    const fixture = TestBed.createComponent(ExerciseCard);
    fixture.componentRef.setInput('plan', planDto);
    fixture.componentRef.setInput('draft', { weightKg, reps: 8, rir: 2, isFailure: false });
    fixture.componentRef.setInput('status', 'InProgress');
    fixture.componentRef.setInput('canEnterSets', true);
    fixture.componentRef.setInput('editingId', editingId);
    fixture.detectChanges();
    const text = () => ((fixture.nativeElement as HTMLElement).textContent ?? '').replace(/\s+/g, ' ');
    return { fixture, text };
  }

  it('pokazuje prošli put i cilj po seriji na istoj težini', () => {
    const { text } = render(plan());

    expect(text()).toContain('Prošli put: 80 kg × 10, 9, 8, 8');
    expect(text()).toContain('Danas po seriji: 10, 9, 9, 8');
    expect(text()).toContain('Ponavljanja · cilj 10');
  });

  it('RIR se objašnjava uz unos, a kod vežbe na vreme ga nema', () => {
    expect(render(plan()).text()).toContain('RIR 2 znači da si stao dva ponavljanja ranije');
    expect(render(plan({ exerciseType: 'Timed', secondsMin: 30, secondsMax: 60 })).text()).not.toContain('RIR');
  });

  it('promašaj donje granice broji ponavljanja u pravom obliku', () => {
    const missed = (reps: number) => {
      const { fixture, text } = render(plan());
      fixture.componentRef.setInput('draft', { weightKg: 80, reps, rir: 0, isFailure: true });
      fixture.detectChanges();
      return text();
    };

    expect(missed(7)).toContain('Promašeno 1 ponavljanje do donje granice');
    expect(missed(5)).toContain('Promašeno 3 ponavljanja do donje granice');
  });

  it('udeo telesne mase i korak opterećenja imaju decimalni zarez', () => {
    const pullUp = plan({ isBodyweight: true, bodyweightLoadKg: 51.2, equipment: 'Bodyweight', targetWeightKg: 5 });
    expect(render(pullUp, 5).text()).toContain('tvoja telesna masa (TM): 51,2 kg.');

    // Korak od 1,25 kg na 5 kg je veći nego što opseg može da upije, pa kartica objašnjava zašto težina stoji.
    const light = plan({ targetWeightKg: 5, weightStepKg: 1.25, lastPerformance: null });
    expect(render(light, 5).text()).toContain('Korak od 1,25 kg je');
  });

  it('na završenom treningu nema ni prošlog puta ni cilja po seriji', () => {
    const { fixture, text } = render(plan());
    fixture.componentRef.setInput('status', 'Completed');
    fixture.componentRef.setInput('canEnterSets', false);
    fixture.detectChanges();

    expect(text()).not.toContain('Prošli put');
    expect(text()).not.toContain('Danas po seriji');
  });

  it('na drugoj težini ostaje prošli put, a cilja po seriji nema', () => {
    const { text } = render(plan(), 82.5);

    expect(text()).toContain('Prošli put: 80 kg × 10, 9, 8, 8');
    expect(text()).not.toContain('Danas po seriji');
    // Cilj ponavljanja je tada onaj iz opsega, kao i ranije.
    expect(text()).toContain('Ponavljanja · cilj 12');
  });

  it('cilj ponavljanja prati seriju koja se unosi, i onu koja se menja', () => {
    const logged = [10, 9].map((reps, index) => ({
      id: `s${index + 1}`, exercisePlanId: 'p1', setNumber: index + 1, weightKg: 80, reps, rir: 2,
      isFailure: false, bodyweightLoadKg: 0, performedAt: '2026-12-17T18:00:00Z',
    }));

    expect(render(plan({ setLogs: logged })).text()).toContain('Ponavljanja · cilj 9');
    expect(render(plan({ setLogs: logged }), 80, 's2').text()).toContain('Ponavljanja · cilj 9');
    expect(render(plan({ setLogs: logged }), 80, 's1').text()).toContain('Ponavljanja · cilj 10');
  });

  it('posle brisanja serije cilj ide po položaju, a serija preko propisanih zadržava poslednji cilj', () => {
    const log = (id: string, setNumber: number, reps: number) => ({
      id, exercisePlanId: 'p1', setNumber, weightKg: 80, reps, rir: 2,
      isFailure: false, bodyweightLoadKg: 0, performedAt: '2026-12-17T18:00:00Z',
    });
    // Serija 2 je obrisana, pa su ostale 1 i 3; serija „3“ je druga po redu.
    const afterDelete = [log('s1', 1, 10), log('s3', 3, 9)];

    expect(render(plan({ setLogs: afterDelete }), 80, 's3').text()).toContain('Ponavljanja · cilj 9');
    expect(render(plan({ setLogs: afterDelete })).text()).toContain('Ponavljanja · cilj 9');

    const allFour = [log('s1', 1, 10), log('s2', 2, 9), log('s3', 3, 9), log('s4', 4, 8)];
    expect(render(plan({ setLogs: allFour })).text()).toContain('Ponavljanja · cilj 8');
  });

  it('serije na različitim težinama se pišu svaka sa svojom težinom, bez cilja po seriji', () => {
    const { text } = render(
      plan({
        lastPerformance: {
          performedAt: '2026-12-10T18:00:00Z',
          sets: [
            { weightKg: 80, reps: 10, rir: 2, isFailure: false, bodyweightLoadKg: 0 },
            { weightKg: 82.5, reps: 8, rir: 2, isFailure: false, bodyweightLoadKg: 0 },
          ],
          commonLoadKg: null,
          targetReps: null,
        },
      }),
    );

    expect(text()).toContain('Prošli put: 80 kg × 10, 82,5 kg × 8');
    expect(text()).not.toContain('Danas po seriji');
  });

  it('uz kalibraciju nema cilja po seriji, jer je prva serija do otkaza', () => {
    const { text } = render(plan({ isCalibration: true }));

    expect(text()).toContain('Prošli put');
    expect(text()).not.toContain('Danas po seriji');
  });

  it('vežba koja nije rađena nema red prošli put', () => {
    expect(render(plan({ lastPerformance: null })).text()).not.toContain('Prošli put');
  });
});

/** Skupljena kartica, obrazloženje iza ikonice i meni sa tri tačke (izveštaj o testiranju). */
describe('ExerciseCard: sažeta kartica i meni', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const logged = (reps: number, index: number) => ({
    id: `s${index + 1}`, exercisePlanId: 'p1', setNumber: index + 1, weightKg: 80, reps, rir: 2,
    isFailure: false, bodyweightLoadKg: 0, performedAt: '2026-12-17T18:00:00Z',
  });

  function plan(overrides: Record<string, unknown> = {}) {
    return {
      id: 'p1', exerciseId: 'e1', exerciseName: 'Bench Press', order: 1, targetSets: 4, prescribedSets: 4,
      repRangeMin: 8, repRangeMax: 12, targetRir: 2, targetWeightKg: 80, weightStepKg: 2.5, equipment: 'Barbell',
      exerciseType: 'Compound', isBodyweight: false, bodyweightLoadKg: 0, setLogs: [] as unknown[],
      exerciseNote: null, lastPerformance: null,
      ...overrides,
    };
  }

  function render(
    planDto: ReturnType<typeof plan>,
    options: { expanded?: boolean; status?: string; weightKg?: number } = {},
  ) {
    const fixture = TestBed.createComponent(ExerciseCard);
    fixture.componentRef.setInput('plan', planDto);
    fixture.componentRef.setInput('draft', { weightKg: options.weightKg ?? 80, reps: 8, rir: 2, isFailure: false });
    fixture.componentRef.setInput('status', options.status ?? 'InProgress');
    fixture.componentRef.setInput('canEnterSets', (options.status ?? 'InProgress') === 'InProgress');
    fixture.componentRef.setInput('exerciseCount', 2);
    fixture.componentRef.setInput('expanded', options.expanded ?? true);
    const expandedChanges: boolean[] = [];
    const swapChanges: boolean[] = [];
    fixture.componentInstance.expandedChange.subscribe((value) => expandedChanges.push(value));
    fixture.componentInstance.swapOpenChange.subscribe((value) => {
      swapChanges.push(value);
      fixture.componentRef.setInput('swapOpen', value);
    });
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const text = () => {
      fixture.detectChanges();
      return (root.textContent ?? '').replace(/\s+/g, ' ');
    };
    const button = (label: string) =>
      Array.from(root.querySelectorAll('button')).find((candidate) => (candidate.textContent ?? '').includes(label));
    return { fixture, root, text, button, expandedChanges, swapChanges };
  }

  function choose(fixture: ComponentFixture<ExerciseCard>, label: string): void {
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.card__more')!.click();
    fixture.detectChanges();
    const items = Array.from(document.querySelectorAll<HTMLButtonElement>('.mat-mdc-menu-item'));
    items.find((item) => (item.textContent ?? '').includes(label))!.click();
    fixture.detectChanges();
  }

  it('skupljena pokazuje naziv, serije u jednom redu i broj, a unosa nema', () => {
    const { root, text, expandedChanges } = render(plan({ setLogs: [10, 9].map(logged) }), { expanded: false });

    expect(text()).toContain('Bench Press');
    expect(text()).toContain('80 kg × 10, 9');
    expect(text()).toContain('2/4');
    expect(root.querySelector('app-weight-stepper')).toBeNull();
    expect(root.querySelector('.card__more')).toBeNull();

    const toggle = root.querySelector<HTMLButtonElement>('.card__toggle')!;
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    toggle.click();
    expect(expandedChanges).toEqual([true]);
  });

  it('skupljena bez serija pokazuje propis, a na odrađenom treningu da vežba nije odrađena', () => {
    expect(render(plan(), { expanded: false, status: 'Planned' }).text()).toContain('4 × 8–12 · 80 kg');
    expect(render(plan(), { expanded: false, status: 'Completed' }).text()).toContain('nije odrađeno');
  });

  it('obrazloženje promenjenog broja serija je iza ikonice', () => {
    const { root, text } = render(plan({ targetSets: 6 }));
    const why = root.querySelector<HTMLButtonElement>('.card__why')!;

    expect(text()).not.toContain('Predlog serija je podignut');
    expect(why.getAttribute('aria-expanded')).toBe('false');

    why.click();
    expect(text()).toContain('Predlog serija je podignut sa 4 na 6');
    expect(why.getAttribute('aria-expanded')).toBe('true');
  });

  it('bez promene broja serija nema ni ikonice', () => {
    expect(render(plan()).root.querySelector('.card__why')).toBeNull();
  });

  it('na završenom treningu nema polja za težinu ni saveta za unos, a serije i belega o neodrađenoj stoje', () => {
    const entering = render(plan({ targetWeightKg: null }), { weightKg: 0 });
    expect(entering.text()).toContain('po osećaju');
    expect(entering.text()).toContain('Serija upisana na nuli');

    const done = render(plan({ targetWeightKg: null, setLogs: [logged(10, 0)] }), { status: 'Completed', weightKg: 0 });
    expect(done.root.querySelector('app-weight-stepper')).toBeNull();
    expect(done.text()).not.toContain('po osećaju');
    expect(done.text()).not.toContain('Serija upisana na nuli');
    expect(done.root.querySelectorAll('.set').length).toBe(1);

    const untouched = render(plan({ targetWeightKg: null }), { status: 'Completed' });
    expect(untouched.text()).toContain('Vežba nije odrađena.');
    expect(untouched.text()).not.toContain('po osećaju');
  });

  it('na završenom treningu TM se objašnjava samo kad je neka serija nosi', () => {
    const own = { ...logged(8, 0), weightKg: 5, bodyweightLoadKg: 80 };
    expect(render(plan({ isBodyweight: true, setLogs: [own] }), { status: 'Completed' }).text()).toContain('TM je telesna masa');
    // Stara serija, upisana pre nego što je telesna masa ušla u račun.
    expect(render(plan({ isBodyweight: true, setLogs: [logged(8, 0)] }), { status: 'Completed' }).text()).not.toContain('TM');
  });

  it('ispravka završenog treninga vraća polje za težinu', () => {
    const { fixture, root } = render(plan({ setLogs: [logged(10, 0)] }), { status: 'Completed' });
    fixture.componentRef.setInput('canEnterSets', true);
    fixture.detectChanges();

    expect(root.querySelector('app-weight-stepper')).not.toBeNull();
    expect(root.querySelector('.entry')).not.toBeNull();
  });

  it('meni nudi belešku, zamenu i uklanjanje, a dugmadi za njih na kartici nema', () => {
    const { fixture, button } = render(plan());

    expect(button('Zameni vežbu')).toBeUndefined();
    expect(button('Ukloni vežbu')).toBeUndefined();
    expect(button('Dodaj belešku')).toBeUndefined();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.card__more')!.click();
    fixture.detectChanges();
    const items = Array.from(document.querySelectorAll('.mat-mdc-menu-item .mat-mdc-menu-item-text')).map((item) =>
      (item.textContent ?? '').trim(),
    );
    expect(items).toEqual(['Dodaj belešku', 'Zameni vežbu', 'Ukloni vežbu']);
  });

  it('beleška iz menija otvara polje sa fokusom, a otkazivanje vraća fokus na tri tačke', async () => {
    const { fixture, root, button } = render(plan());

    choose(fixture, 'Dodaj belešku');
    await fixture.whenStable();
    expect(document.activeElement).toBe(root.querySelector('textarea'));

    button('Otkaži')!.click();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(document.activeElement).toBe(root.querySelector('.card__more'));
  });

  it('zamena iz menija otvara izbor i vodi fokus na njega', async () => {
    const { fixture, root, swapChanges } = render(plan());

    choose(fixture, 'Zameni vežbu');
    http.expectOne((request) => request.url.endsWith('/sessions/plans/p1/alternatives')).flush([]);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(swapChanges).toEqual([true]);
    expect(document.activeElement).toBe(root.querySelector('.swap'));
  });

  it('uklanjanje iz menija traži potvrdu, sa fokusom na objašnjenju', async () => {
    const { fixture, root, text, button } = render(plan());

    choose(fixture, 'Ukloni vežbu');
    await fixture.whenStable();

    expect(text()).toContain('Ukloni do kraja bloka');
    expect(document.activeElement).toBe(root.querySelector('app-remove-exercise .edit__hint'));

    // Odustajanje: dugme koje je imalo fokus nestaje, pa se fokus vraća na tri tačke.
    button('Odustani')!.click();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(document.activeElement).toBe(root.querySelector('.card__more'));
  });

  it('kad se otvorena kartica skupi, fokus koji je pao na stranu ide na naziv vežbe', async () => {
    const { fixture, root, button } = render(plan());
    const add = button('Dodaj seriju')!;
    add.focus();
    expect(document.activeElement).toBe(add);

    fixture.componentRef.setInput('expanded', false);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(document.activeElement).toBe(root.querySelector('.card__toggle'));
  });

  it('skupljanje ne pomera fokus kad nije bio u kartici (Safari dodirom ne fokusira dugme)', async () => {
    const { fixture } = render(plan());
    (document.activeElement as HTMLElement | null)?.blur();
    expect(document.activeElement).toBe(document.body);

    fixture.componentRef.setInput('expanded', false);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(document.activeElement).toBe(document.body);
  });

  it('sačuvana beleška i otkucan tekst ostaju kad se kartica skupi i ponovo otvori', async () => {
    const { fixture, root, text, button } = render(plan());

    choose(fixture, 'Dodaj belešku');
    const field = () => root.querySelector('textarea')!;
    field().value = 'Sedište 4';
    field().dispatchEvent(new Event('input'));
    button('Sačuvaj')!.click();
    http.expectOne((request) => request.method === 'PUT' && request.url.endsWith('/exercises/e1/note')).flush({
      note: 'Sedište 4',
    });

    fixture.componentRef.setInput('expanded', false);
    fixture.detectChanges();
    fixture.componentRef.setInput('expanded', true);
    expect(text()).toContain('Sedište 4');

    // Izmena koja je otvorena kad se kartica skupi čeka na istom mestu.
    button('Izmeni')!.click();
    fixture.detectChanges();
    field().value = 'Sedište 5';
    field().dispatchEvent(new Event('input'));
    fixture.componentRef.setInput('expanded', false);
    fixture.detectChanges();
    fixture.componentRef.setInput('expanded', true);
    fixture.detectChanges();
    expect(field().value).toBe('Sedište 5');
  });

  it('uklanjanje koje čeka server stiže do ekrana i kad se kartica u međuvremenu skupi', async () => {
    const { fixture, button } = render(plan());
    const removed: unknown[] = [];
    fixture.componentInstance.removed.subscribe((session) => removed.push(session));

    choose(fixture, 'Ukloni vežbu');
    button('Ukloni do kraja bloka')!.click();
    const request = http.expectOne((candidate) => candidate.method === 'DELETE' && candidate.url.endsWith('/sessions/plans/p1'));

    fixture.componentRef.setInput('expanded', false);
    fixture.detectChanges();
    request.flush({ id: 's1', exercisePlans: [] });

    expect(removed.length).toBe(1);
  });

  it('potvrda uklanjanja na koju lifter nije odgovorio zatvara se kad se kartica skupi', () => {
    const { fixture, text } = render(plan());

    choose(fixture, 'Ukloni vežbu');
    expect(text()).toContain('Ukloni do kraja bloka');

    fixture.componentRef.setInput('expanded', false);
    fixture.detectChanges();
    fixture.componentRef.setInput('expanded', true);

    expect(text()).not.toContain('Ukloni do kraja bloka');
  });

  it('greška uklanjanja ili beleške na skupljenoj kartici ide ekranu, a na otvorenoj ostaje na kartici', () => {
    const { fixture, root, button } = render(plan());
    const failures: string[] = [];
    fixture.componentInstance.failed.subscribe((message) => failures.push(message));

    // Uklanjanje poslato, pa kartica skupljena pre odgovora.
    choose(fixture, 'Ukloni vežbu');
    button('Ukloni do kraja bloka')!.click();
    const removal = http.expectOne((request) => request.method === 'DELETE' && request.url.endsWith('/sessions/plans/p1'));
    fixture.componentRef.setInput('expanded', false);
    fixture.detectChanges();
    removal.flush('', { status: 0, statusText: 'Unknown Error' });
    expect(failures).toEqual(['Vežba nije uklonjena. Pokušaj ponovo.']);

    // Beleška čija greška stigne dok je kartica otvorena se ne javlja dvaput.
    fixture.componentRef.setInput('expanded', true);
    fixture.detectChanges();
    choose(fixture, 'belešku');
    const field = root.querySelector('textarea')!;
    field.value = 'Sedište 4';
    field.dispatchEvent(new Event('input'));
    button('Sačuvaj')!.click();
    http
      .expectOne((request) => request.method === 'PUT' && request.url.endsWith('/exercises/e1/note'))
      .flush('', { status: 0, statusText: 'Unknown Error' });
    expect(failures.length).toBe(1);

    // A ona koja stigne posle skupljanja ide ekranu.
    button('Sačuvaj')!.click();
    const note = http.expectOne((request) => request.method === 'PUT' && request.url.endsWith('/exercises/e1/note'));
    fixture.componentRef.setInput('expanded', false);
    fixture.detectChanges();
    note.flush('', { status: 0, statusText: 'Unknown Error' });
    expect(failures.length).toBe(2);
    expect(failures[1]).toContain('Beleška nije sačuvana');
  });

  it('skupljanje ne otima fokus koji je već na drugom mestu', async () => {
    const { fixture } = render(plan());
    const elsewhere = document.createElement('button');
    document.body.appendChild(elsewhere);
    try {
      elsewhere.focus();

      fixture.componentRef.setInput('expanded', false);
      fixture.detectChanges();
      await fixture.whenStable();

      expect(document.activeElement).toBe(elsewhere);
    } finally {
      elsewhere.remove();
    }
  });
});

/** Vežba na vreme: unos u sekundama, bez rezerve, otkaza i svega što bi obećalo sledeću težinu. */
describe('ExerciseCard: vežba na vreme', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  });

  const plank = {
    id: 'p1', exerciseId: 'e1', exerciseName: 'Plank', order: 1, targetSets: 3, prescribedSets: 3,
    repRangeMin: 0, repRangeMax: 0, secondsMin: 30, secondsMax: 60, targetRir: 0, targetWeightKg: null as number | null,
    weightStepKg: 1, equipment: 'Bodyweight', exerciseType: 'Timed', isBodyweight: false, bodyweightLoadKg: 0,
    setLogs: [] as SetLogDto[], exerciseNote: null, lastPerformance: null as LastPerformanceDto | null,
  };
  const set = (seconds: number, weightKg = 0): SetLogDto => ({
    id: `s${seconds}`, exercisePlanId: 'p1', setNumber: 1, weightKg, reps: 0, seconds, rir: 0, isFailure: false,
    bodyweightLoadKg: 0, performedAt: '2026-12-17T18:00:00Z',
  });

  function render(planDto: ExercisePlanDto, inputs: Record<string, unknown> = {}) {
    const fixture = TestBed.createComponent(ExerciseCard);
    const changes: Partial<SetDraft>[] = [];
    fixture.componentRef.setInput('plan', planDto);
    fixture.componentRef.setInput('draft', initialDraft(planDto));
    fixture.componentRef.setInput('status', 'InProgress');
    fixture.componentRef.setInput('canEnterSets', true);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.componentInstance.draftChange.subscribe((change) => changes.push(change));
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const text = () => (root.textContent ?? '').replace(/\s+/g, ' ');
    const press = (label: string) => {
      root.querySelector<HTMLButtonElement>(`[aria-label="${label}"]`)!.click();
      return changes.at(-1);
    };
    return { fixture, root, text, press, changes };
  }

  it('traži trajanje, a rezervu, otkaz i maksimum ne pominje', () => {
    const { root, text } = render(plank);

    expect(text()).toContain('30–60 s');
    expect(text()).toContain('Dodatno opterećenje');
    expect(text()).toContain('Trajanje (s) · cilj 60');
    expect(text()).toContain('Kad sve serije stignu do 60 s');
    expect(text()).not.toMatch(/RIR|otkaz|1RM|Ponavljanja|ponavljanja/);
    expect(root.querySelector<HTMLInputElement>('.reps__input')!.value).toBe('30');
    expect(root.querySelector<HTMLButtonElement>('.entry__add')!.disabled).toBe(false);
  });

  it('dugmad idu na sledećih pet sekundi, u granicama koje server prima', () => {
    const at = (seconds: number) => render(plank, { draft: { ...initialDraft(plank), seconds } });

    expect(at(45).press('Duže trajanje')).toEqual({ seconds: 50 });
    expect(at(47).press('Duže trajanje')).toEqual({ seconds: 50 });
    expect(at(47).press('Kraće trajanje')).toEqual({ seconds: 45 });
    expect(at(5).press('Kraće trajanje')).toEqual({ seconds: 1 });
    expect(at(600).press('Duže trajanje')).toEqual({ seconds: 600 });
    expect(at(1).root.querySelector<HTMLButtonElement>('[aria-label="Kraće trajanje"]')!.disabled).toBe(true);
  });

  it('otkucano trajanje se svodi u granice, a prazno polje ne menja ništa', () => {
    const { root, changes } = render(plank);
    const field = root.querySelector<HTMLInputElement>('.reps__input')!;
    const type = (value: string) => {
      field.value = value;
      field.dispatchEvent(new Event('change'));
      return [changes.at(-1), field.value];
    };

    expect(type('900')).toEqual([{ seconds: 600 }, '600']);
    expect(type('')).toEqual([{ seconds: 30 }, '30']);
  });

  it('serije, propis i prošli put pišu sekunde, a težinu samo kad je ima', () => {
    const last = { performedAt: '2026-12-10T18:00:00Z', sets: [set(45), set(40)], commonLoadKg: 0, targetReps: null };
    const { root, text } = render({ ...plank, setLogs: [set(50, 10)], lastPerformance: last });

    expect(text()).toContain('Prošli put: 45 s, 40 s');
    expect(root.querySelector('.set')!.textContent).toContain('10 kg × 50 s');
    expect(root.querySelector('.set')!.textContent).not.toContain('RIR');

    expect(render(plank, { expanded: false }).text()).toContain('3 × 30–60 s');
    expect(render({ ...plank, targetWeightKg: 0 }, { expanded: false }).text()).not.toContain('kg');
    expect(render({ ...plank, targetWeightKg: 10 }, { expanded: false }).text()).toContain('3 × 30–60 s · 10 kg');
  });

  it('nula na spravi nije upozorenje, a u deloadu nema saveta za napredak', () => {
    const { text } = render({ ...plank, equipment: 'Machine' }, { isDeload: true, asksForMore: false });

    expect(text()).not.toContain('ne daje ni procenu');
    expect(text()).not.toContain('Napreduj kroz trajanje');
  });

  it('prenetoj težini piše odakle je, a nuli ne', () => {
    const carried = { ...plank, targetWeightIsEstimate: true, targetWeightIsCarried: true };

    const loaded = render({ ...carried, targetWeightKg: 24 }).text();
    expect(loaded).toContain('Težina je preneta iz ranije nedelje ovog bloka.');
    expect(loaded).not.toContain('Predlog je');

    expect(render({ ...carried, targetWeightKg: 0 }).text()).not.toContain('Težina je preneta');
  });

  it('zamena kaže da ostaju trajanje i serije, a ne opseg i maksimum', () => {
    const { fixture, text } = render(plank);
    fixture.componentInstance.swapOpenChange.subscribe((open) => fixture.componentRef.setInput('swapOpen', open));
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.card__more')!.click();
    fixture.detectChanges();
    Array.from(document.querySelectorAll<HTMLButtonElement>('.mat-mdc-menu-item'))
      .find((item) => (item.textContent ?? '').includes('Zameni vežbu'))!.click();
    fixture.detectChanges();
    TestBed.inject(HttpTestingController)
      .expectOne((request) => request.url.endsWith('/sessions/plans/p1/alternatives'))
      .flush([{ exerciseId: 'e2', name: 'Bočni plank', equipment: 'Bodyweight', isCustom: true }]);
    fixture.detectChanges();

    expect(text()).toContain('Trajanje i serije ostaju, a opterećenje biraš ponovo.');
    expect(text()).not.toContain('maksimuma nove vežbe');
  });

  /** Trening započet pre nego što je vežba postala na vreme: jedinicu određuje propis, a obećanja nema ni tada. */
  it('propis u ponavljanjima na vežbi na vreme i dalje traži ponavljanja, bez saveta o sledećoj težini', () => {
    const inReps = { ...plank, repRangeMin: 10, repRangeMax: 20, secondsMin: null, secondsMax: null, targetRir: 1 };
    const { text } = render(inReps, { draft: { weightKg: 2, reps: 20, seconds: null, rir: 0, isFailure: true } });

    expect(text()).toContain('Ponavljanja · cilj');
    expect(text()).toContain('RIR');
    expect(text()).not.toMatch(/sledeći put|1RM|Korak od/);
  });
});
