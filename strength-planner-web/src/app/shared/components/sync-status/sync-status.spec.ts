import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { QueuedSet } from '../../../core/sets/queued-set';
import { SyncStatus } from './sync-status';

describe('SyncStatus', () => {
  it('seriju koja čeka opisuje u jedinici u kojoj je urađena', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const status = TestBed.createComponent(SyncStatus).componentInstance as unknown as { describe(set: Partial<QueuedSet>): string };
    const describeSet = (set: Partial<QueuedSet>) => status.describe({ dayLabel: 'Day A', exerciseName: 'X', deleted: false, ...set });

    expect(describeSet({ weightKg: 82.5, reps: 8, seconds: null })).toBe('Dan A · X: 82,5 kg × 8');
    expect(describeSet({ weightKg: 0, reps: 0, seconds: 45 })).toBe('Dan A · X: 45 s');
    expect(describeSet({ weightKg: 24, reps: 0, seconds: 45 })).toBe('Dan A · X: 24 kg × 45 s');
  });
});
