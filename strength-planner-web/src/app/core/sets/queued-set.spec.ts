import { WorkoutSessionDto } from '../models/training.models';
import { mergeQueued, QueuedSet } from './queued-set';

/** What the workout screen shows while some sets wait on the phone. */
describe('mergeQueued', () => {
  const logged = {
    id: 'a', exercisePlanId: 'p1', setNumber: 1, weightKg: 100, reps: 8, rir: 2, isFailure: false,
    bodyweightLoadKg: 0, performedAt: '2026-12-03T10:00:00Z',
  };

  const session = {
    id: 's1',
    exercisePlans: [{ id: 'p1', exerciseId: 'e1', setLogs: [logged] }],
  } as unknown as WorkoutSessionDto;

  function waiting(overrides: Partial<QueuedSet> = {}): QueuedSet {
    return {
      id: 'b', userId: 'u', sessionId: 's1', planId: 'p1', exerciseId: 'e1', dayLabel: 'Day A',
      exerciseName: 'Bench Press', bodyweightLoadKg: 0, weightKg: 105, reps: 6, seconds: null, rir: 1, isFailure: false,
      loggedAt: Date.UTC(2026, 11, 3, 10, 5), order: 1, revision: 0, attempted: false, stored: false,
      dirty: false, deleted: false, status: 'pending', reason: null, serverErrors: 0, ...overrides,
    };
  }

  const setsOf = (queued: QueuedSet[]) => mergeQueued(session, queued)!.exercisePlans[0].setLogs;

  it('adds a waiting set after the ones the server has, with the next number', () => {
    const sets = setsOf([waiting(), waiting({ id: 'c', order: 2, reps: 5 })]);

    expect(sets.map((set) => [set.id, set.setNumber, set.reps])).toEqual([['a', 1, 8], ['b', 2, 6], ['c', 3, 5]]);
    expect(sets[1].performedAt).toBe('2026-12-03T10:05:00.000Z');
  });

  it('lays a newer change over the server copy, and leaves an older one under it', () => {
    expect(setsOf([waiting({ id: 'a', dirty: true })])[0].weightKg).toBe(105);
    expect(setsOf([waiting({ id: 'a', dirty: false })])[0].weightKg).toBe(100);
  });

  it('shows a waiting hold with its seconds, and a set an older version queued without them', () => {
    const old = waiting({ id: 'c', order: 2 }) as Partial<QueuedSet>;
    delete old.seconds;

    const sets = setsOf([waiting({ reps: 0, seconds: 45, rir: 0 }), old as QueuedSet]);

    expect(sets.map((set) => [set.reps, set.seconds])).toEqual([[8, undefined], [0, 45], [6, null]]);
  });

  it('hides a set whose deletion waits, and shows it again if the server refuses', () => {
    expect(setsOf([waiting({ id: 'a', deleted: true })])).toEqual([]);
    expect(setsOf([waiting({ id: 'a', deleted: true, status: 'rejected' })])).toHaveLength(1);
  });

  it('shows a set whose deletion was refused even when the screen has not read it yet', () => {
    expect(setsOf([waiting({ deleted: true, stored: true, status: 'rejected' })]).map((set) => set.id)).toEqual(['a', 'b']);
  });

  it('does not put a set under another exercise than it was done on', () => {
    expect(setsOf([waiting({ exerciseId: 'e2' })])).toHaveLength(1);
  });

  it('leaves another workout as it is', () => {
    expect(mergeQueued(session, [waiting({ sessionId: 's2' })])).toBe(session);
    expect(mergeQueued(null, [waiting()])).toBeNull();
  });
});
