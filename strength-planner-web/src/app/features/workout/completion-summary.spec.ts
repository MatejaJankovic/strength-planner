import { TestBed } from '@angular/core/testing';
import { CompletedExerciseSummaryDto, CompleteSessionResultDto, LoadDropCause } from '../../core/models/training.models';
import { CompletionSummary } from './completion-summary';
import { announcedDeloadWeek, durationLabel, recordDropReason, tonnageChange, totalsLabel } from './workout-totals';

const totals = (setCount: number, tonnageKg: number, weekNumber = 3, durationMinutes: number | null = null) => ({
  weekNumber,
  setCount,
  tonnageKg,
  durationMinutes,
});

describe('rezime vežbe na vreme', () => {
  function chips(nextWeightKg: number): string {
    const fixture = TestBed.createComponent(CompletionSummary);
    fixture.componentRef.setInput('outcome', {
      sessionId: 's1', status: 'Completed', volumeAdjustments: [],
      exercises: [{
        exercisePlanId: 'p1', exerciseId: 'e1', exerciseName: 'Plank', isTimed: true, e1Rm: null, isPr: false, setCount: 3,
        usedWeightKg: nextWeightKg, nextWeightKg, weightChangeKg: null, weightIncreased: false, isBodyweight: false,
        bodyweightLoadKg: 0, loadFloorReached: false,
      } satisfies CompletedExerciseSummaryDto],
    });
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  }

  it('prenetu težinu piše, a „Sledeće 0 kg“ ne', () => {
    expect(chips(10)).toContain('10 kg');
    expect(chips(0)).not.toContain('Sledeće');
    expect(chips(0)).toMatch(/Serije\s*3/);
  });
});

describe('zbir treninga u rečima', () => {
  it('trajanje', () => {
    expect([1, 52, 60, 65, 120].map(durationLabel)).toEqual(['1 min', '52 min', '1 h', '1 h 5 min', '2 h']);
  });

  it('serije u tačnoj množini, tonaža sa tačkom za hiljade, a nula se ne piše', () => {
    expect(totalsLabel(totals(16, 7627.6))).toBe('16 serija, 7.628 kg');
    expect(totalsLabel(totals(1, 800))).toBe('1 serija, 800 kg');
    expect(totalsLabel(totals(3, 0))).toBe('3 serije');
  });

  it('razlika tonaže ima znak, a bez razlike je nema', () => {
    expect(tonnageChange(totals(1, 5420), totals(1, 5100))).toBe('+320 kg');
    expect(tonnageChange(totals(1, 4100), totals(1, 5400.4))).toBe('−1.300 kg');
    expect(tonnageChange(totals(1, 5100.2), totals(1, 5100))).toBeNull();
  });

  it('deload koji je pokrenuo ovaj trening ima svoju poruku, pa se ne najavljuje dvaput', () => {
    const result = { nextDeloadWeek: 4 } as CompleteSessionResultDto;

    expect(announcedDeloadWeek(result)).toBe(4);
    expect(announcedDeloadWeek({ ...result, autoDeload: { deloadWeek: 4 } } as CompleteSessionResultDto)).toBeNull();
    expect(announcedDeloadWeek({} as CompleteSessionResultDto)).toBeNull();
  });

  it('razlog pada se piše samo uz rekord, a pred deload stoji iznad spiska', () => {
    const reason = (isPr: boolean, loadDropCause: LoadDropCause | null) => recordDropReason({ isPr, loadDropCause });

    expect(reason(true, 'HarderThanPlanned')).toContain('teži od plana');
    expect(reason(true, 'LighterPrescription')).toContain('sledeća nedelja traži');
    expect(reason(true, 'UnconfirmedRecord')).toContain('polazi od ranije');
    expect(reason(true, 'Deload')).toBeNull();
    expect(reason(true, null)).toBeNull();
    expect(reason(false, 'HarderThanPlanned')).toBeNull();
  });
});

describe('CompletionSummary', () => {
  const exercise = (overrides: Partial<CompletedExerciseSummaryDto> = {}): CompletedExerciseSummaryDto => ({
    exercisePlanId: 'p1',
    exerciseId: 'e1',
    exerciseName: 'Bench Press',
    e1Rm: 101,
    isPr: false,
    setCount: 4,
    usedWeightKg: 77.5,
    nextWeightKg: 75,
    weightChangeKg: -2.5,
    weightIncreased: false,
    isBodyweight: false,
    bodyweightLoadKg: 0,
    loadFloorReached: false,
    ...overrides,
  });

  function render(result: Partial<CompleteSessionResultDto>): HTMLElement {
    const fixture = TestBed.createComponent(CompletionSummary);
    fixture.componentRef.setInput('outcome', {
      sessionId: 's1',
      status: 'Completed',
      exercises: [],
      volumeAdjustments: [],
      ...result,
    });
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  const text = (element: Element) => (element.textContent ?? '').replace(/\s+/g, ' ').trim();

  it('piše zbir, trajanje i prošli trening istog dana', () => {
    const root = render({ totals: totals(16, 5420, 3, 65), previousTotals: totals(15, 5100, 2, 50) });

    expect(text(root)).toContain('16 serija, 5.420 kg · 1 h 5 min od prve do poslednje serije');
    expect(text(root)).toContain('Prošli put (nedelja 2): 15 serija, 5.100 kg. Razlika u tonaži: +320 kg.');
  });

  it('bez prošlog treninga i bez trajanja o njima ne piše ništa', () => {
    const root = render({ totals: totals(2, 800) });

    expect(text(root)).toContain('2 serije, 800 kg');
    expect(text(root)).not.toContain('Prošli put');
    expect(text(root)).not.toContain('od prve do poslednje');
  });

  it('vežba bez serija piše „nije odrađeno“, a odrađena ne', () => {
    const root = render({
      exercises: [exercise(), exercise({ exercisePlanId: 'p2', exerciseName: 'Face Pull', setCount: 0, e1Rm: null })],
    });
    const items = [...root.querySelectorAll('.summary__item')].map(text);

    expect(items[0]).not.toContain('nije odrađeno');
    expect(items[1]).toContain('nije odrađeno');
  });

  it('objašnjava samo oznake koje stoje na spisku', () => {
    const terms = (root: HTMLElement) => [...root.querySelectorAll('summary')].map((term) => text(term).replace(/info_outline$/, ''));

    expect(terms(render({ exercises: [exercise({ e1Rm: null })] }))).toEqual([]);
    expect(terms(render({ exercises: [exercise({ e1Rm: 100 })] }))).toEqual(['Šta je e1RM?']);
    expect(terms(render({ exercises: [exercise({ e1Rm: 100, isBodyweight: true, nextWeightKg: 5 })] }))).toEqual(['Šta je e1RM?', 'Šta je TM?']);
  });

  it('izmenjen predlog imenuje dan i mišić na srpskom', () => {
    const root = render({
      volumeAdjustments: [
        { sessionId: 's2', dayLabel: 'Day B', exerciseName: 'Cable Fly', fromSets: 4, toSets: 5, muscle: 'Chest', reason: 'WeeklyTarget' },
      ],
    });
    const item = root.querySelector('.adjustment')!;

    expect(text(item.querySelector('.adjustment__where')!)).toBe('Dan B');
    expect(text(item.querySelector('.adjustment__muscle')!)).toBe('Grudi');
  });

  it('procena i ocena umora imaju decimalni zarez', () => {
    const root = render({
      exercises: [exercise({ e1Rm: 101.55 })],
      autoDeload: { triggeredByWeek: 2, deloadWeek: 3, fatigueScore: 0.654 } as CompleteSessionResultDto['autoDeload'],
    });

    expect(text(root)).toContain('101,6 kg');
    expect(text(root)).toContain('(ocena 0,65)');
  });

  it('najavljuje deload i objašnjava strelice', () => {
    const root = render({ nextDeloadWeek: 4, exercises: [exercise({ loadDropCause: 'Deload' })] });

    expect(text(root)).toContain('Nedelja 4 je deload.');
    expect(text(root)).toContain('odmor, a ne korak nazad');
  });

  it('uz rekord i strelicu nadole stoji razlog', () => {
    const root = render({ exercises: [exercise({ isPr: true, loadDropCause: 'HarderThanPlanned' })] });

    expect(text(root)).toContain('75 kg ↓ −2,5');
    expect(text(root)).toContain('Rekord je iz najbolje serije.');
  });
});
