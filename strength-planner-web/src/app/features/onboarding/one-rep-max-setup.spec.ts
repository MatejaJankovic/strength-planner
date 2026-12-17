import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { OneRepMaxSetup } from './one-rep-max-setup';

/**
 * The 1RM screen holds numbers the lifter types before anything is saved, so the two things that went
 * wrong there were between the field and the model: a typed test-set number that the screen showed
 * and the model did not use (G4), and a typed maximum that "Nastavi na plan" dropped without a word
 * (G6).
 */
describe('OneRepMaxSetup', () => {
  let fixture: ComponentFixture<OneRepMaxSetup>;
  let http: HttpTestingController;

  const catalog = [
    { id: 'bench', name: 'Bench Press', isBodyweight: false },
    { id: 'squat', name: 'Back Squat', isBodyweight: false },
  ];

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [OneRepMaxSetup],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([{ path: 'plan', children: [] }])],
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OneRepMaxSetup);
    http.expectOne((request) => request.url.endsWith('/exercises')).flush(catalog);
    http.expectOne((request) => request.method === 'GET' && request.url.endsWith('/onerepmax')).flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  function screen(): any {
    return fixture.componentInstance as any;
  }

  function row(exerciseId: string): any {
    return screen().rows().find((candidate: { exerciseId: string }) => candidate.exerciseId === exerciseId);
  }

  function field(value: string): HTMLInputElement {
    const input = document.createElement('input');
    input.value = value;
    return input;
  }

  it('writes the 12-rep cap back into the test-set field, also on a second entry over it', () => {
    const bench = row('bench');
    const first = field('20');
    screen().setTestReps(bench, first.value, first);
    expect(first.value).toBe('12');

    // The model already holds 12, so Angular would not rewrite the field; it used to keep showing 30.
    const second = field('30');
    screen().setTestReps(bench, second.value, second);
    expect(second.value).toBe('12');
    expect(screen().setDraftOf(bench).reps).toBe(12);
  });

  it('keeps the typed maximum when its field is emptied', () => {
    const bench = row('bench');
    screen().onInput(bench, '100');

    const emptied = field('');
    screen().onInput(bench, emptied.value, emptied);

    expect(screen().valueOf(bench)).toBe(100);
    expect(emptied.value).toBe('100');
  });

  it('saves a typed maximum before going on to the plan', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl');
    screen().onInput(row('bench'), '100');

    screen().continueToPlan();

    const saved = http.expectOne((request) => request.method === 'POST' && request.url.endsWith('/onerepmax'));
    expect(saved.request.body).toEqual({ exerciseId: 'bench', valueKg: 100 });
    expect(navigate).not.toHaveBeenCalled();

    saved.flush({ id: 'r1', exerciseId: 'bench', exercise: 'Bench Press', valueKg: 100, source: 'Manual' });

    expect(navigate).toHaveBeenCalledWith('/plan');
  });

  it('stays on the screen and says so when the maximum could not be saved', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl');
    screen().onInput(row('bench'), '100');

    screen().continueToPlan();
    http
      .expectOne((request) => request.method === 'POST' && request.url.endsWith('/onerepmax'))
      .flush(null, { status: 503, statusText: 'Unavailable' });

    expect(navigate).not.toHaveBeenCalled();
    expect(screen().saveError()).toBeTruthy();
    expect(screen().valueOf(row('bench'))).toBe(100);
  });

  it('goes straight on when nothing typed is waiting', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl');

    screen().continueToPlan();

    http.expectNone((request) => request.method === 'POST');
    expect(navigate).toHaveBeenCalledWith('/plan');
  });
});
