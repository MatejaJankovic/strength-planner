import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { WorkoutDashboard } from './workout-dashboard';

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

  function plan(weeks: Array<Array<ReturnType<typeof session>>>) {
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

  function open(dto: object): void {
    TestBed.configureTestingModule({
      imports: [WorkoutDashboard],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(WorkoutDashboard);
    http.expectOne((request) => request.url.endsWith('/onerepmax')).flush([]);
    http.expectOne((request) => request.url.endsWith('/mesocycles/active')).flush(dto);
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

  it('points at the first planned workout when nothing is under way', () => {
    open(plan([[session('a', 'Completed'), session('b', 'Planned')], [session('c', 'Planned')]]));

    expect(highlighted().href).toBe('/session/b');
    expect(highlighted().text).toContain('Sledeći trening');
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
