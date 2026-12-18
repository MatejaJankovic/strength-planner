import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ExerciseCard } from './exercise-card';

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

    expect(text()).toContain('Prošli put: 80 kg × 10, 82.5 kg × 8');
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
