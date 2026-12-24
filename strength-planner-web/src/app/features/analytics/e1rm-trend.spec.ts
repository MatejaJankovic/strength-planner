import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, input } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { LineChart } from '../../shared/components/line-chart/line-chart';
import { E1rmTrend } from './e1rm-trend';

/** Grafik crta na platnu, kog u jsdom-u nema. */
@Component({ selector: 'app-line-chart', template: '' })
class ChartStub {
  readonly labels = input<string[]>([]);
  readonly values = input<number[]>([]);
  readonly seriesLabel = input('');
}

describe('E1rmTrend', () => {
  const CATALOGUE = [
    { id: 'hold', name: 'Bočni plank', type: 'Timed' },
    { id: 'bench', name: 'Bench Press', type: 'Compound' },
    { id: 'curl', name: 'Curl', type: 'Isolation' },
    { id: 'old', name: 'Stara vežba', type: 'Compound', isArchived: true },
    { id: 'squat', name: 'Squat', type: 'Compound' },
  ];

  const open = async (recorded: { exerciseId: string; exercise: string }[], points: unknown[] = []) => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    TestBed.overrideComponent(E1rmTrend, { remove: { imports: [LineChart] }, add: { imports: [ChartStub] } });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(E1rmTrend);
    http.expectOne((request) => request.url.endsWith('/analytics/e1rm')).flush(recorded);
    http.expectOne((request) => request.url.endsWith('/exercises')).flush(CATALOGUE);
    fixture.detectChanges();
    await fixture.whenStable();
    const trend = http.expectOne((request) => request.url.includes('/analytics/e1rm/'));
    trend.flush(points);
    fixture.detectChanges();
    http.verify();

    const root = fixture.nativeElement as HTMLElement;
    return {
      chart: () => fixture.debugElement.query(By.directive(ChartStub)).componentInstance as ChartStub,
      opened: trend.request.url.split('/').at(-1),
      shown: root.querySelector('select')!.value,
      groups: [...root.querySelectorAll('optgroup')].map((group) => [
        group.label,
        ...[...group.querySelectorAll('option')].map((option) => option.textContent!.trim()),
      ]),
      root,
    };
  };

  it('prvo nudi vežbe sa procenom, redom kojim stižu, i otvara poslednju rađenu', async () => {
    const { opened, shown, groups } = await open([
      { exerciseId: 'squat', exercise: 'Squat' },
      { exerciseId: 'bench', exercise: 'Bench Press' },
    ]);

    expect([opened, shown]).toEqual(['squat', 'squat']);
    expect(groups).toEqual([
      ['Sa procenom, od poslednje rađene', 'Squat', 'Bench Press'],
      ['Još bez procene', 'Curl'],
    ]);
  });

  /** Katalog je već u kešu, a procene kasne: prva vežba kataloga ne sme da izgleda kao izabrana vežba bez procene. */
  it('dok procene ne stignu, ne tvrdi da ih nema', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    TestBed.overrideComponent(E1rmTrend, { remove: { imports: [LineChart] }, add: { imports: [ChartStub] } });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(E1rmTrend);
    http.expectOne((request) => request.url.endsWith('/exercises')).flush(CATALOGUE);
    fixture.detectChanges();
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;

    expect(root.textContent).toContain('Učitavam trend');
    expect(root.textContent).not.toContain('Nema procena');
    expect(root.querySelectorAll('option')).toHaveLength(0);

    http.expectOne((request) => request.url.endsWith('/analytics/e1rm')).flush([{ exerciseId: 'squat', exercise: 'Squat' }]);
    fixture.detectChanges();
    await fixture.whenStable();
    expect(root.querySelector('select')!.value).toBe('squat');
    http.expectOne((request) => request.url.endsWith('/analytics/e1rm/squat')).flush([]);
  });

  /** Arhivirana vežba se ne nudi za rad, ali njena istorija ostaje. */
  it('arhivirana vežba sa procenom je u spisku, a bez nje nije', async () => {
    const { groups } = await open([{ exerciseId: 'old', exercise: 'Stara vežba' }]);

    expect(groups[0]).toEqual(['Sa procenom, od poslednje rađene', 'Stara vežba']);
    expect(groups[1]).toEqual(['Još bez procene', 'Bench Press', 'Curl', 'Squat']);
  });

  /** Vežba na vreme nema maksimum; kao prva po abecedi bi ekran otvorila praznim grafikonom. */
  it('bez ijedne procene nudi ostale, bez vežbe na vreme', async () => {
    const { opened, groups } = await open([]);

    expect(opened).toBe('bench');
    expect(groups).toEqual([['Još bez procene', 'Bench Press', 'Curl', 'Squat']]);
  });

  it('broj i razlika imaju zarez, a pad pravi znak minus', async () => {
    const { root } = await open(
      [{ exerciseId: 'bench', exercise: 'Bench Press' }],
      [
        { valueKg: 106.25, recordedAt: '2026-11-09T10:00:00Z', isTyped: false },
        { valueKg: 103.75, recordedAt: '2026-12-16T10:00:00Z', isTyped: false },
      ],
    );

    expect(root.querySelector('.trend-summary__value')!.textContent!.trim()).toBe('103,8 kg');
    expect(root.querySelector('.trend-summary__delta')!.textContent!.trim()).toBe('↓ −2,5 kg');
  });

  it('oznake na grafiku nose godinu tek kad istorija pređe granicu godine', async () => {
    const labels = async (first: string) => {
      TestBed.resetTestingModule();
      const { chart } = await open(
        [{ exerciseId: 'bench', exercise: 'Bench Press' }],
        [
          { valueKg: 100, recordedAt: first, isTyped: false },
          { valueKg: 105, recordedAt: '2026-12-16T10:00:00Z', isTyped: false },
        ],
      );
      return chart().labels();
    };

    expect(await labels('2026-11-09T10:00:00Z')).toEqual(['9. 11.', '16. 12.']);
    expect(await labels('2025-12-16T10:00:00Z')).toEqual(['16. 12. 2025.', '16. 12. 2026.']);
  });

  it('poslednja vrednost koja je uneta ručno ne zove se procena', async () => {
    const lifted = { valueKg: 100, recordedAt: '2026-11-09T10:00:00Z', isTyped: false };
    const typed = { valueKg: 120, recordedAt: '2026-12-16T10:00:00Z', isTyped: true };
    const label = async (points: unknown[]) => {
      TestBed.resetTestingModule();
      const { root } = await open([{ exerciseId: 'bench', exercise: 'Bench Press' }], points);
      return root.querySelector('.trend-summary__label')!.textContent!.trim();
    };

    expect(await label([lifted, typed])).toBe('Poslednji maksimum (unet)');
    expect(await label([typed, lifted])).toBe('Poslednji e1RM');
  });
});
