import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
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
});
