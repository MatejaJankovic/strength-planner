import { TestBed } from '@angular/core/testing';
import { PersonalRecordDto } from '../../core/models/analytics.models';
import { PrList } from './pr-list';

describe('PrList', () => {
  const bench: PersonalRecordDto = {
    exerciseId: 'bench',
    exercise: 'Bench Press',
    bestE1Rm: 120,
    bestE1RmAt: '2026-12-16T10:00:00Z',
    bestE1RmIsTyped: false,
    bestWeight: 100,
    bestWeightAt: '2026-11-09T10:00:00Z',
    isBodyweight: false,
  };

  const metrics = (record: PersonalRecordDto) => {
    const fixture = TestBed.createComponent(PrList);
    fixture.componentRef.setInput('records', [record]);
    fixture.detectChanges();
    return [...(fixture.nativeElement as HTMLElement).querySelectorAll('.pr__metric')].map((metric) =>
      metric.textContent!.trim().replace(/\s+/g, ' '),
    );
  };

  it('svaki broj nosi svoj datum', () => {
    expect(metrics(bench)).toEqual([
      'Najbolji e1RM 120 kg Postignuto 16. 12. 2026.',
      'Najveća težina 100 kg Postignuto 9. 11. 2026.',
    ]);
  });

  it('ručno unet maksimum je unet, a ne postignut, i kad je težina podignuta', () => {
    expect(metrics({ ...bench, bestE1RmIsTyped: true })).toEqual([
      'Najbolji e1RM 120 kg Uneto 16. 12. 2026.',
      'Najveća težina 100 kg Postignuto 9. 11. 2026.',
    ]);
  });

  it('procena ima jednu decimalu, a podignuta težina obe', () => {
    expect(metrics({ ...bench, bestE1Rm: 106.25, bestWeight: 81.25 })).toEqual([
      'Najbolji e1RM 106,3 kg Postignuto 16. 12. 2026.',
      'Najveća težina 81,25 kg Postignuto 9. 11. 2026.',
    ]);
  });

  it('bez podignute serije nema ni datuma uz crticu', () => {
    expect(metrics({ ...bench, bestE1RmIsTyped: true, bestWeight: null, bestWeightAt: null })[1]).toBe('Najveća težina -');
  });
});
