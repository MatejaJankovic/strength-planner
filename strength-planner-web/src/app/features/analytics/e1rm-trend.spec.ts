import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { E1rmTrend } from './e1rm-trend';

describe('E1rmTrend', () => {
  /** Vežba na vreme nema maksimum; kao prva po abecedi bi ekran otvorila praznim grafikonom. */
  it('vežbu na vreme ne nudi i ne otvara je kao prvu', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(E1rmTrend);
    http.expectOne((request) => request.url.endsWith('/exercises')).flush([
      { id: 'hold', name: 'Bočni plank', type: 'Timed' },
      { id: 'bench', name: 'Bench Press', type: 'Compound' },
    ]);
    fixture.detectChanges();
    await fixture.whenStable();

    const trend = http.expectOne((request) => request.url.includes('bench') || request.params.get('exerciseId') === 'bench');
    trend.flush([]);
    fixture.detectChanges();
    expect([...(fixture.nativeElement as HTMLElement).querySelectorAll('option')].map((option) => option.textContent!.trim())).toEqual([
      'Bench Press',
    ]);
    http.verify();
  });
});
