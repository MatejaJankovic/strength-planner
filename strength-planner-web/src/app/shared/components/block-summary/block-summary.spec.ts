import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BlockSummaryDto } from '../../../core/models/analytics.models';
import { BlockSummary } from './block-summary';

describe('BlockSummary', () => {
  let http: HttpTestingController;

  const progress = (index: number, changePercent: number) => ({
    exerciseId: `e${index}`,
    exercise: `Vežba ${index}`,
    firstWeek: 1,
    first: { weightKg: 100, reps: 8, rir: 1, isFailure: false, bodyweightLoadKg: 0 },
    lastWeek: 5,
    last: { weightKg: 107.5, reps: 8, rir: 0, isFailure: true, bodyweightLoadKg: 0 },
    changePercent,
  });
  const block = (overrides: Partial<BlockSummaryDto> = {}): BlockSummaryDto => ({
    mesocycleId: 'm1',
    name: 'Blok',
    isFinished: true,
    hasNextBlock: false,
    completedSessions: 15,
    skippedSessions: 1,
    totalSessions: 16,
    setCount: 312,
    tonnageKg: 84500,
    exercises: [progress(1, 6.25), progress(2, 0), progress(3, -5)],
    notComparable: 0,
    records: [{ exerciseId: 'e1', exercise: 'Vežba 1', valueKg: 106.25, previousKg: 98 }],
    ...overrides,
  });

  function render() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(BlockSummary);
    fixture.componentRef.setInput('mesocycleId', 'm1');
    const settled: (BlockSummaryDto | null)[] = [];
    fixture.componentInstance.settled.subscribe((summary) => settled.push(summary));
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const text = () => {
      fixture.detectChanges();
      return (root.textContent ?? '').replace(/\s+/g, ' ');
    };
    const answer = (id: string) =>
      http.expectOne((request) => request.url.endsWith('/block-summary') && request.params.get('mesocycleId') === id);
    return { fixture, root, text, answer, settled };
  }

  afterEach(() => http.verify());

  it('piše treninge, tonažu, promenu po vežbi i rekord sa onim što je oborio', () => {
    const { root, text, answer, settled } = render();
    const summary = block();
    answer('m1').flush(summary);

    expect(text()).toContain('15 od 16 treninga, 1 preskočen · 312 serija · 84.500 kg');
    expect(text()).toContain('Veća kod 1 od 3.');
    const rows = [...root.querySelectorAll('.bsum__row')].map((row) => (row.textContent ?? '').replace(/\s+/g, ' ').trim());
    expect(rows[0]).toBe('Vežba 1+6,3%Nedelja 1: 100 kg × 8, RIR 1 →nedelja 5: 107,5 kg × 8, otkaz');
    expect(rows[1]).toContain('0%');
    expect(rows[2]).toContain('−5%');
    expect(rows[3]).toBe('Vežba 1106,3 kgdo tada 98 kg');
    expect(settled).toEqual([summary]);
  });

  it('pokazuje pet vežbi, a dugme otvara i zatvara ostale', () => {
    const { fixture, root, answer } = render();
    answer('m1').flush(block({ exercises: [1, 2, 3, 4, 5, 6, 7].map((index) => progress(index, 8 - index)), records: [] }));
    fixture.detectChanges();
    const rows = () => root.querySelectorAll('.bsum__row').length;
    const more = root.querySelector<HTMLButtonElement>('.bsum__more')!;

    expect(rows()).toBe(5);
    expect(more.textContent).toContain('Prikaži sve vežbe (7)');
    more.click();
    fixture.detectChanges();
    expect(rows()).toBe(7);
    expect(more.getAttribute('aria-expanded')).toBe('true');
    more.click();
    fixture.detectChanges();
    expect(rows()).toBe(5);
  });

  it('telesna masa se piše i objašnjava, a vežbe bez para se broje', () => {
    const { text, answer } = render();
    const pullUp = {
      ...progress(1, 5),
      first: { weightKg: 0, reps: 8, rir: 1, isFailure: false, bodyweightLoadKg: 80 },
      last: { weightKg: 5, reps: 8, rir: 1, isFailure: false, bodyweightLoadKg: 80 },
    };
    answer('m1').flush(block({ exercises: [pullUp], notComparable: 4 }));

    expect(text()).toContain('TM × 8, RIR 1 →nedelja 5: TM + 5 kg × 8, RIR 1');
    expect(text()).toContain('TM je telesna masa koju vežba nosi, i ulazi u procenat.');
    expect(text()).toContain('Vežbe bez takvog para: 4.');
  });

  it('kad se telesna masa promenila, piše uz obe serije', () => {
    const { text, answer } = render();
    const set = { weightKg: 0, reps: 8, rir: 1, isFailure: false };
    answer('m1').flush(
      block({
        exercises: [
          { ...progress(1, 5), first: { ...set, bodyweightLoadKg: 80 }, last: { ...set, weightKg: 2.5, bodyweightLoadKg: 84.5 } },
        ],
      }),
    );

    expect(text()).toContain('Nedelja 1: TM (80 kg) × 8, RIR 1 →nedelja 5: TM (84,5 kg) + 2,5 kg × 8, RIR 1');
  });

  it('rekord koji bi na jednu decimalu bio isti broj piše se na dve', () => {
    const { text, answer } = render();
    answer('m1').flush(block({ records: [{ exerciseId: 'e1', exercise: 'Bench', valueKg: 133.33, previousKg: 133.25 }] }));

    expect(text()).toContain('133,33 kgdo tada 133,25 kg');
  });

  it('i rekordi se skraćuju na pet', () => {
    const { fixture, root, answer } = render();
    const records = [1, 2, 3, 4, 5, 6].map((index) => ({ exerciseId: `r${index}`, exercise: `R${index}`, valueKg: 100, previousKg: 90 }));
    answer('m1').flush(block({ exercises: [], records }));
    fixture.detectChanges();
    const more = root.querySelector<HTMLButtonElement>('.bsum__more')!;

    expect(root.querySelectorAll('.bsum__row').length).toBe(5);
    expect(more.textContent).toContain('Prikaži sve rekorde (6)');
    more.click();
    fixture.detectChanges();
    expect(root.querySelectorAll('.bsum__row').length).toBe(6);
  });

  it('blok bez uporedivih procena to kaže, a blok bez serija ne piše ni nulu ni tonažu', () => {
    const { text, answer } = render();
    answer('m1').flush(block({ exercises: [], records: [] }));
    expect(text()).toContain('promena ne može da se izmeri');
    TestBed.resetTestingModule();

    const empty = render();
    empty.answer('m1').flush(block({ completedSessions: 0, skippedSessions: 16, setCount: 0, tonnageKg: 0, exercises: [], records: [] }));
    expect(empty.text()).toContain('0 od 16 treninga, 16 preskočenih');
    expect(empty.text()).not.toContain('serija');
    expect(empty.text()).not.toContain('kg');
  });

  it('neuspelo učitavanje se javlja i može da se ponovi', () => {
    const { root, text, answer, settled } = render();
    answer('m1').flush('', { status: 500, statusText: 'Server Error' });

    expect(text()).toContain('Rezime bloka nije učitan.');
    expect(settled).toEqual([null]);
    root.querySelector<HTMLButtonElement>('.bsum__more')!.click();
    answer('m1').flush(block());
    expect(text()).toContain('15 od 16');
  });

  it('odgovor za blok koji se više ne gleda se odbacuje', () => {
    const { fixture, text, answer, settled } = render();
    const late = answer('m1');
    fixture.componentRef.setInput('mesocycleId', 'm2');
    fixture.detectChanges();
    answer('m2').flush(block({ mesocycleId: 'm2', completedSessions: 3 }));
    late.flush(block({ completedSessions: 9 }));

    expect(text()).toContain('3 od 16');
    expect(settled.length).toBe(1);
  });
});
