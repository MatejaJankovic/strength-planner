import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { localIsoDate } from '../../shared/local-date';
import { WorkoutDashboard } from './workout-dashboard';

@Component({ template: '' })
class Blank {}

/**
 * G7: a workout under way in a later week was not highlighted; "Sledeći trening" pointed at an
 * earlier planned one, so the lifter had to hunt for the workout they had started.
 */
describe('WorkoutDashboard', () => {
  let fixture: ComponentFixture<WorkoutDashboard>;
  let http: HttpTestingController;

  function session(id: string, status: string) {
    return { id, status, dayLabel: `Dan ${id}`, weekNumber: 1, isDeload: false, exercisePlans: [] };
  }

  function plan(weeks: Array<Array<ReturnType<typeof session> & { date?: string; doneAt?: string | null }>>) {
    return {
      id: 'm1',
      name: 'Blok',
      goal: 'Hypertrophy',
      startDate: '2026-12-14',
      durationWeeks: weeks.length,
      isActive: true,
      weeks: weeks.map((sessions, index) => ({
        id: `w${index + 1}`,
        weekNumber: index + 1,
        isDeload: false,
        sessions,
      })),
    };
  }

  function open(dto: object, status = 200): void {
    TestBed.configureTestingModule({
      imports: [WorkoutDashboard],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(WorkoutDashboard);
    http.expectOne((request) => request.url.endsWith('/onerepmax')).flush([]);
    http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush(dto, { status, statusText: 'x' });
    fixture.detectChanges();
  }

  function highlighted(): { text: string; href: string | null } {
    const link = (fixture.nativeElement as HTMLElement).querySelector<HTMLAnchorElement>('.session--next');
    return { text: link?.textContent?.replace(/\s+/g, ' ') ?? '', href: link?.getAttribute('href') ?? null };
  }

  afterEach(() => http.verify());

  it('puts a workout in progress first, even when an earlier one is still planned', () => {
    open(plan([[session('a', 'Planned')], [session('b', 'InProgress')]]));

    expect(highlighted().href).toBe('/session/b');
    expect(highlighted().text).toContain('Nastavi trening');
  });

  const page = () => {
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };
  const words = (element: Element | null | undefined) => (element?.textContent ?? '').replace(/\s+/g, ' ').trim();

  it('početak plana i ocena umora pišu se na srpskom', () => {
    const dto = plan([[session('a', 'Completed')], [session('b', 'Planned')]]);
    open({ ...dto, weeks: [{ ...dto.weeks[0], fatigueScore: 0.426 }, dto.weeks[1]] });

    expect(words(page())).toMatch(/Početak ?14\. 12\. 2026\./);
    expect(words(page())).toContain('Umor 0,43');
  });

  it('otvorena nedelja objašnjava deload i ocenu umora, a obična nema šta', () => {
    const dto = plan([[session('a', 'Planned')], [session('b', 'Planned')], [session('c', 'Planned')]]);
    open({ ...dto, weeks: [dto.weeks[0], { ...dto.weeks[1], fatigueScore: 0.4 }, { ...dto.weeks[2], isDeload: true }] });

    const terms = [...page().querySelectorAll('.week')].map((week) => words(week.querySelector('summary')).replace('info_outline', ''));
    expect(terms).toEqual(['', 'Šta je ocena umora?', 'Šta je deload?']);
  });

  it('dan ugrađenog šablona piše na srpskom', () => {
    open(plan([[{ ...session('a', 'Planned'), dayLabel: 'Day A' }]]));

    expect(words(page().querySelector('.session__day'))).toBe('Dan A');
  });

  describe('datumi', () => {
    it('odrađen trening nosi dan kad je odrađen, a planiran onaj iz plana', () => {
      open(
        plan([
          [
            { ...session('a', 'Planned'), date: '2026-01-05T00:00:00Z' },
            { ...session('b', 'InProgress'), date: '2026-01-06T00:00:00Z', doneAt: null },
            { ...session('c', 'Completed'), date: '2026-01-07T00:00:00Z', doneAt: '2026-01-09T12:00:00Z' },
            session('d', 'Planned'),
          ],
        ]),
      );

      expect([...page().querySelectorAll('.session__date')].map(words)).toEqual([
        'pon, 5. 1.',
        'uto, 6. 1.',
        'pet, 9. 1.',
      ]);
    });

    it('današnji trening je istaknut', () => {
      open(
        plan([
          [
            { ...session('a', 'Planned'), date: '2020-01-06T00:00:00Z' },
            { ...session('b', 'Planned'), date: `${localIsoDate()}T00:00:00Z` },
          ],
        ]),
      );

      const today = page().querySelectorAll('.session__date--today');
      expect(today.length).toBe(1);
      expect(today[0].closest('.session')?.getAttribute('href')).toBe('/session/b');
      expect(words(today[0])).toMatch(/^danas, /);
    });
  });

  describe('završene nedelje', () => {
    it('stoje u jednom redu dok ih vežbač ne otvori', () => {
      open(plan([[session('a', 'Completed'), session('b', 'Skipped')], [session('c', 'Planned')]]));
      const toggle = () => page().querySelector<HTMLButtonElement>('.week__toggle')!;
      const links = () => [...page().querySelectorAll('.session')].map((link) => link.getAttribute('href'));

      expect([...toggle().querySelectorAll('span')].map(words)).toEqual(['Nedelja 1', '1 od 2 treninga']);
      expect(toggle().getAttribute('aria-expanded')).toBe('false');
      expect(page().querySelectorAll('.week__toggle').length).toBe(1);
      expect(links()).toEqual(['/session/c']);

      toggle().click();
      expect(toggle().getAttribute('aria-expanded')).toBe('true');
      expect(links()).toEqual(['/session/a', '/session/b', '/session/c']);

      toggle().click();
      expect(links()).toEqual(['/session/c']);
    });
  });

  describe('napomena o maksimumima', () => {
    const exercise = (id: string) => ({ exerciseId: id, exerciseName: `Vežba ${id}`, isBodyweight: false });
    const dto = () => plan([[{ ...session('a', 'Planned'), exercisePlans: [exercise('1'), exercise('2')] as never[] }]]);

    function openWithMaxima(answer: (request: ReturnType<HttpTestingController['expectOne']>) => void) {
      TestBed.configureTestingModule({
        imports: [WorkoutDashboard],
        providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
      });
      http = TestBed.inject(HttpTestingController);
      fixture = TestBed.createComponent(WorkoutDashboard);
      const maxima = http.expectOne((request) => request.url.endsWith('/onerepmax'));
      http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush(dto());
      expect(page().querySelector('.missing')).toBeNull();
      answer(maxima);
    }

    it('ne tvrdi da maksimuma nema dok ih ne pročita', () => {
      openWithMaxima((request) => request.flush([{ exerciseId: '1' }]));

      expect(words(page().querySelector('.missing'))).toContain('1 vežba u ovom bloku nema poznat maksimum');
      expect(words(page().querySelector('.missing strong'))).toBe('Vežba 2');
    });

    it('ne tvrdi to ni kad čitanje ne uspe', () => {
      openWithMaxima((request) => request.flush('', { status: 500, statusText: 'Server Error' }));

      expect(page().querySelector('.missing')).toBeNull();
    });

    it('slaže broj sa imenicom', () => {
      open(dto());

      expect(words(page().querySelector('.missing'))).toContain('2 vežbe u ovom bloku nemaju poznat maksimum');
    });
  });

  /** Merenje je lažno (jsdom ne postavlja stranu), pa se proverava samo koliko se pomera i kada. */
  describe('povratak na isto mesto', () => {
    let harness: RouterTestingHarness;
    let scrollBy: ReturnType<typeof vi.spyOn>;
    let tops: Record<string, number>;

    async function start(dto: object) {
      TestBed.configureTestingModule({
        providers: [
          provideHttpClient(),
          provideHttpClientTesting(),
          provideRouter([
            { path: 'workout', component: WorkoutDashboard },
            { path: 'session/:id', component: Blank },
            { path: 'profile', component: Blank },
          ]),
        ],
      });
      http = TestBed.inject(HttpTestingController);
      scrollBy = vi.spyOn(window, 'scrollBy').mockImplementation(() => undefined);
      tops = {};
      vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(function (this: Element) {
        const key = this.getAttribute('data-session') ?? this.getAttribute('data-week') ?? '';
        return { top: tops[key] ?? 0 } as DOMRect;
      });
      harness = await RouterTestingHarness.create();
      await visit('/workout', dto);
    }

    async function visit(url: string, dto?: object) {
      await harness.navigateByUrl(url);
      if (dto) {
        http.expectOne((request) => request.url.endsWith('/onerepmax')).flush([]);
        http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush(dto);
        harness.detectChanges();
        await harness.fixture.whenStable();
      }
    }

    async function tap(id: string, top: number) {
      tops = { [id]: top };
      harness.routeNativeElement!.querySelector<HTMLElement>(`[data-session="${id}"]`)!.click();
      await harness.fixture.whenStable();
    }

    afterEach(() => vi.restoreAllMocks());

    const two = (second: string) => plan([[session('a', 'Completed')], [session('b', second), session('c', 'Planned')]]);

    it('trening sa kog se došlo stoji gde je i stajao', async () => {
      await start(two('Planned'));
      await tap('c', 300);
      tops = { c: 1500 };
      await visit('/workout', two('Planned'));

      expect(scrollBy).toHaveBeenCalledTimes(1);
      expect(scrollBy).toHaveBeenCalledWith({ top: 1200, behavior: 'instant' });
    });

    it('kad se njegova nedelja u međuvremenu skupila, važi njen red', async () => {
      const last = (status: string) => plan([[session('a', status)], [session('b', 'Planned')]]);
      await start(last('InProgress'));
      await tap('a', 200);
      tops = { w1: 700 };
      await visit('/workout', last('Completed'));

      expect(scrollBy).toHaveBeenCalledWith({ top: 500, behavior: 'instant' });
    });

    const flush = async (path: string, body: object | null, status = 200) => {
      http.expectOne((request) => request.url.endsWith(path)).flush(body, { status, statusText: 'x' });
      harness.detectChanges();
      await harness.fixture.whenStable();
    };

    it('vraća se čim se lista pojavi, i još jednom kad stignu napomene iznad nje', async () => {
      await start(two('Planned'));
      await tap('c', 300);
      tops = { c: 1500 };
      await visit('/workout');
      await flush('/mesocycles/active', two('Planned'));
      expect(scrollBy).toHaveBeenCalledTimes(1);

      tops = { c: 340 };
      await flush('/onerepmax', []);
      expect(scrollBy).toHaveBeenCalledTimes(2);
      expect(scrollBy).toHaveBeenLastCalledWith({ top: 40, behavior: 'instant' });
    });

    it('ne pomera stranu kad je vežbač već dodirne', async () => {
      await start(two('Planned'));
      await tap('c', 300);
      await visit('/workout');
      await flush('/mesocycles/active', two('Planned'));
      window.dispatchEvent(new Event('touchmove'));
      await flush('/onerepmax', []);

      expect(scrollBy).toHaveBeenCalledTimes(1);
    });

    it('mesto preživi neuspelo učitavanje i „Pokušaj ponovo“', async () => {
      await start(two('Planned'));
      await tap('c', 300);
      tops = { c: 1500 };
      await visit('/workout');
      await flush('/onerepmax', []);
      await flush('/mesocycles/active', null, 500);
      expect(scrollBy).not.toHaveBeenCalled();

      harness.routeNativeElement!.querySelector<HTMLElement>('.retry')!.click();
      await flush('/onerepmax', []);
      await flush('/mesocycles/active', two('Planned'));
      expect(scrollBy).toHaveBeenLastCalledWith({ top: 1200, behavior: 'instant' });
    });

    it('i posle ponovljenog učitavanja čeka napomene koje stižu posle liste', async () => {
      await start(two('Planned'));
      await tap('c', 300);
      await visit('/workout');
      await flush('/onerepmax', null, 500);
      await flush('/mesocycles/active', null, 500);
      harness.routeNativeElement!.querySelector<HTMLElement>('.retry')!.click();
      await flush('/mesocycles/active', two('Planned'));
      expect(scrollBy).toHaveBeenCalledTimes(1);

      await flush('/onerepmax', []);
      expect(scrollBy).toHaveBeenCalledTimes(2);
    });

    it('trening otvoren iz istorije ne vraća mesto nekog drugog', async () => {
      await start(two('Planned'));
      await tap('c', 300);
      await visit('/profile');
      await visit('/session/star');
      await visit('/workout', two('Planned'));

      expect(scrollBy).not.toHaveBeenCalled();
    });

    it('otvorena završena nedelja ostaje otvorena', async () => {
      await start(two('Planned'));
      harness.routeNativeElement!.querySelector<HTMLElement>('.week__toggle')!.click();
      harness.detectChanges();
      await tap('a', 100);
      await visit('/workout', two('Planned'));

      expect(harness.routeNativeElement!.querySelector('[data-session="a"]')).not.toBeNull();
    });

    it('sa druge strane se počinje od vrha', async () => {
      await start(two('Planned'));
      await tap('c', 300);
      await visit('/profile');
      await visit('/workout', two('Planned'));

      expect(scrollBy).not.toHaveBeenCalled();
    });

    it('trening koji je završio blok vraća na vrh, gde je rezime', async () => {
      await start(plan([[session('a', 'InProgress')]]));
      await tap('a', 300);
      await visit('/workout', plan([[session('a', 'Completed')]]));
      http.expectOne((request) => request.url.endsWith('/block-summary')).flush('', { status: 500, statusText: 'x' });
      harness.detectChanges();
      await harness.fixture.whenStable();

      expect(scrollBy).not.toHaveBeenCalled();
    });
  });

  it('points at the first planned workout when nothing is under way', () => {
    open(plan([[session('a', 'Completed'), session('b', 'Planned')], [session('c', 'Planned')]]));

    expect(highlighted().href).toBe('/session/b');
    expect(highlighted().text).toContain('Sledeći trening');
  });

  it('bez plana „Napravi plan" vodi pravo u čarobnjak', () => {
    open(plan([]), 404);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    [...page().querySelectorAll('button')].find((button) => words(button).includes('Napravi plan'))!.click();

    expect(navigate).toHaveBeenCalledWith(['/plan'], { queryParams: { novi: 1 } });
  });

  it('„Unesi maksimume" se posle vraća na trening', () => {
    const lift = { id: 'e', exerciseId: 'row', exerciseName: 'Barbell Row', isBodyweight: false };
    open(plan([[{ ...session('a', 'Planned'), exercisePlans: [lift] as never[] }]]));
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    [...page().querySelectorAll('button')].find((button) => words(button).includes('Unesi maksimume'))!.click();

    expect(navigate).toHaveBeenCalledWith(['/onboarding'], { queryParams: { posle: 'trening' } });
  });

  /** Izveštaj o testiranju: posle 16/16 treninga ostaje spisak završenih nedelja, bez sledećeg koraka. */
  describe('završen blok', () => {
    const finished = () => plan([[session('a', 'Completed')], [session('b', 'Skipped')]]);
    const summary = (hasNextBlock: boolean) => ({
      mesocycleId: 'm1', name: 'Blok', isFinished: true, hasNextBlock, completedSessions: 1, skippedSessions: 1,
      totalSessions: 2, setCount: 0, tonnageKg: 0, exercises: [], notComparable: 0, records: [],
    });
    const text = () => {
      fixture.detectChanges();
      return ((fixture.nativeElement as HTMLElement).textContent ?? '').replace(/\s+/g, ' ');
    };
    const isSummary = (request: { url: string }) => request.url.endsWith('/block-summary');
    const next = () => (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.next-plan');

    it('pokazuje rezime i vodi u čarobnjak za sledeći plan', () => {
      open(finished());
      expect(text()).toContain('Završen blok');
      // Dok se ne zna ide li plan dalje, ne nudi se ništa.
      expect(next()).toBeNull();
      http.expectOne(isSummary).flush(summary(false));
      expect(text()).toContain('Napravi sledeći plan');

      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      next()!.click();
      expect(navigate).toHaveBeenCalledWith(['/plan'], { queryParams: { novi: 1 } });
    });

    it('kad plan ima još blokova, vodi na sledeći blok, a ne na nov plan', () => {
      open(finished());
      http.expectOne(isSummary).flush(summary(true));

      expect(text()).toContain('Otvori sledeći blok');
      expect(text()).not.toContain('Napravi sledeći plan');
    });

    it('i bez rezimea nudi sledeći korak', () => {
      open(finished());
      http.expectOne(isSummary).flush('', { status: 500, statusText: 'Server Error' });

      expect(text()).toContain('Napravi sledeći plan');
    });

    it('blok sa treningom koji čeka nema rezime', () => {
      open(plan([[session('a', 'Completed'), session('b', 'Planned')]]));

      http.expectNone(isSummary);
      expect(text()).toContain('Aktivni plan');
    });
  });
});
