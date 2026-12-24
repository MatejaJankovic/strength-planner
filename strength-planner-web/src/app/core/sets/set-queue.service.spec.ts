import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { EMPTY } from 'rxjs';
import { SessionService } from '../api/session.service';
import { TOKEN_KEY } from '../auth/auth-token-storage';
import { NewQueuedSet } from './queued-set';
import {
  RETRY_DELAYS_MS,
  SEND_TIMEOUT_MS,
  SERVER_ERRORS_BEFORE_DISCARD,
  SetConfirmation,
  SetQueue,
} from './set-queue.service';
import { SET_QUEUE_PREFIX } from './set-queue-storage';

const tokenOf = (account: string) => `h.${btoa(JSON.stringify({ sub: account }))}.s`;

/**
 * The waiting sets: what leaves the phone, in what order, and what stays when something goes wrong. Each test is
 * one way a set could be lost, sent twice, or end up in the wrong place.
 */
describe('SetQueue', () => {
  let queue: SetQueue;
  let http: HttpTestingController;
  let confirmations: SetConfirmation[];

  function start(): void {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    queue = TestBed.inject(SetQueue);
    http = TestBed.inject(HttpTestingController);
    confirmations = [];
    queue.confirmed$.subscribe((confirmation) => confirmations.push(confirmation));
  }

  beforeEach(() => {
    localStorage.clear();
    localStorage.setItem(TOKEN_KEY, tokenOf('lifter'));
    start();
  });

  afterEach(() => {
    http.verify();
    queue.reset();
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  function newSet(overrides: Partial<NewQueuedSet> = {}): NewQueuedSet {
    return {
      sessionId: 's1',
      planId: 'p1',
      exerciseId: 'e1',
      dayLabel: 'Day A',
      exerciseName: 'Bench Press',
      bodyweightLoadKg: 0,
      weightKg: 100,
      reps: 8,
      seconds: null,
      rir: 2,
      isFailure: false,
      ...overrides,
    };
  }

  const settle = () => new Promise<void>((resolve) => setTimeout(resolve, 0));

  const post = () => http.expectOne((request) => request.method === 'POST');
  const put = (id: string) => http.expectOne((request) => request.method === 'PUT' && request.url.endsWith(`/sets/${id}`));
  const del = (id: string) =>
    http.expectOne((request) => request.method === 'DELETE' && request.url.endsWith(`/sets/${id}`));

  async function answer(request: TestRequest, overrides: Record<string, unknown> = {}): Promise<void> {
    const body = request.request.body as Record<string, unknown>;
    request.flush({ id: body['id'], exercisePlanId: 'p1', setNumber: 1, ...body, ...overrides });
    await settle();
  }

  async function fail(request: TestRequest, status: number): Promise<void> {
    if (status === 0) {
      request.error(new ProgressEvent('error'), { status: 0 });
    } else {
      request.flush({}, { status, statusText: 'x' });
    }
    await settle();
  }

  function stored(): string[] {
    return Object.keys(localStorage).filter((key) => key.startsWith(SET_QUEUE_PREFIX));
  }

  it('sends a set with the id chosen on the phone, its exercise and its age, and lets go of it on the answer', async () => {
    vi.spyOn(Date, 'now').mockReturnValue(1_000_000);
    const set = queue.add(newSet())!;
    const request = post();

    expect(request.request.url).toContain('/exercise-plans/p1/sets');
    expect(request.request.body).toEqual({
      weightKg: 100, reps: 8, seconds: null, rir: 2, isFailure: false, id: set.id, exerciseId: 'e1', ageSeconds: 0,
    });
    expect(stored()).toEqual([`${SET_QUEUE_PREFIX}lifter.${set.id}`]);

    await answer(request);

    expect(queue.items()).toEqual([]);
    expect(stored()).toEqual([]);
    expect(confirmations.map((confirmation) => confirmation.kind)).toEqual(['saved']);
  });

  it('keeps a set that got no answer, and sends it again under the same id, older', async () => {
    const clock = vi.spyOn(Date, 'now').mockReturnValue(1_000_000);
    const set = queue.add(newSet())!;
    await fail(post(), 0);

    expect(queue.items()).toHaveLength(1);
    expect(queue.items()[0].attempted).toBe(true);

    clock.mockReturnValue(1_090_000);
    void queue.flush();
    const again = post();
    expect(again.request.body.id).toBe(set.id);
    expect(again.request.body.ageSeconds).toBe(90);
    await answer(again);
    expect(queue.items()).toEqual([]);
  });

  it('tries again by itself after a wait', async () => {
    vi.useFakeTimers();
    queue.add(newSet());
    post().error(new ProgressEvent('error'), { status: 0 });
    await vi.advanceTimersByTimeAsync(RETRY_DELAYS_MS[0] - 1);
    http.expectNone((request) => request.method === 'POST');

    await vi.advanceTimersByTimeAsync(1);

    post().flush({ id: 'x' });
    await vi.advanceTimersByTimeAsync(0);
  });

  it('gives up a send that hangs, and keeps the set', async () => {
    vi.useFakeTimers();
    queue.add(newSet());
    const request = post();

    await vi.advanceTimersByTimeAsync(SEND_TIMEOUT_MS + 1);

    expect(request.cancelled).toBe(true);
    expect(queue.items()).toHaveLength(1);
    expect(queue.items()[0].status).toBe('pending');
  });

  it('tries again when the connection comes back', async () => {
    queue.add(newSet());
    await fail(post(), 0);

    window.dispatchEvent(new Event('online'));

    await answer(post());
    expect(queue.items()).toEqual([]);
  });

  it('sends one at a time, in the order the sets were logged', async () => {
    queue.add(newSet({ reps: 8 }));
    queue.add(newSet({ reps: 7 }));

    const first = post();
    expect(first.request.body.reps).toBe(8);
    await answer(first);

    const second = post();
    expect(second.request.body.reps).toBe(7);
    await answer(second);
  });

  it('holds back later sets while an earlier one gets no answer', async () => {
    queue.add(newSet({ reps: 8 }));
    queue.add(newSet({ reps: 7 }));
    await fail(post(), 503);

    // The set logged meanwhile prompts one more try, and it is the earlier set that is tried.
    const again = post();
    expect(again.request.body.reps).toBe(8);
    await fail(again, 503);

    http.expectNone((request) => request.method === 'POST');
    expect(queue.items()).toHaveLength(2);
  });

  it.each([400, 404, 409])('marks a set the server refuses with %i, says why, and goes on', async (status) => {
    queue.add(newSet({ reps: 8 }));
    queue.add(newSet({ reps: 7 }));
    await fail(post(), status);

    await answer(post());

    expect(queue.items()).toHaveLength(1);
    expect(queue.items()[0].status).toBe('rejected');
    expect(queue.items()[0].reason).toBeTruthy();
  });

  it('sends a refused set again when asked to', async () => {
    const set = queue.add(newSet())!;
    await fail(post(), 409);

    queue.retry(set.id);

    await answer(post());
    expect(queue.items()).toEqual([]);
  });

  it.each([401, 403])('stops at %i without refusing the set', async (status) => {
    queue.add(newSet());
    await fail(post(), status);

    expect(queue.items()[0].status).toBe('pending');
  });

  it('counts server errors, so a set that always fails can be given up', async () => {
    const set = queue.add(newSet())!;
    await fail(post(), 500);
    for (let attempt = 1; attempt < SERVER_ERRORS_BEFORE_DISCARD; attempt++) {
      void queue.flush();
      await fail(post(), 500);
    }

    expect(queue.items()[0].serverErrors).toBe(SERVER_ERRORS_BEFORE_DISCARD);
    queue.discard(set.id);
    expect(stored()).toEqual([]);
  });

  it('drops a set deleted before it was ever sent, without telling the server', async () => {
    queue.add(newSet({ reps: 8 }));
    const waiting = queue.add(newSet({ reps: 7 }))!;
    queue.remove(waiting.id);

    await answer(post());

    http.expectNone(() => true);
    expect(queue.items()).toEqual([]);
  });

  it('removes from the server a set deleted while it was on its way', async () => {
    const set = queue.add(newSet())!;
    const request = post();
    queue.remove(set.id);

    await answer(request);
    del(set.id).flush(null);
    await settle();

    expect(queue.items()).toEqual([]);
    expect(confirmations.map((confirmation) => confirmation.kind)).toEqual(['deleted']);
  });

  /** The server may have it although no answer came: it is sent again (and found there) and only then deleted. */
  it('sends again before deleting a set whose answer was lost', async () => {
    const set = queue.add(newSet())!;
    await fail(post(), 0);

    queue.remove(set.id);

    await answer(post());
    del(set.id).flush({}, { status: 404, statusText: 'Not Found' });
    await settle();
    expect(queue.items()).toEqual([]);
  });

  it('forgets a deleted set the server refuses to take: it does not have it', async () => {
    const set = queue.add(newSet())!;
    await fail(post(), 0);
    queue.remove(set.id);

    await fail(post(), 409);

    http.expectNone((request) => request.method === 'DELETE');
    expect(queue.items()).toEqual([]);
  });

  it('keeps a deletion the server refuses, as refused', async () => {
    const set = queue.add(newSet())!;
    const request = post();
    queue.remove(set.id);
    await answer(request);

    del(set.id).flush({}, { status: 409, statusText: 'Conflict' });
    await settle();

    expect(queue.items()[0]).toMatchObject({ deleted: true, stored: true, status: 'rejected' });
  });

  it('says what the server stored when a set is given up while its send is under way', async () => {
    const set = queue.add(newSet())!;
    const request = post();
    queue.discard(set.id);

    await answer(request);

    expect(queue.items()).toEqual([]);
    expect(confirmations.map((confirmation) => confirmation.kind)).toEqual(['elsewhere', 'saved']);
  });

  it('says nothing of it to another account', async () => {
    const set = queue.add(newSet())!;
    const request = post();
    queue.discard(set.id);
    localStorage.setItem(TOKEN_KEY, tokenOf('someone-else'));

    await answer(request);

    expect(confirmations.map((confirmation) => confirmation.kind)).toEqual(['elsewhere']);
  });

  it('keeps a set that is changed after the server refused to delete it', async () => {
    const set = queue.add(newSet())!;
    const request = post();
    queue.remove(set.id);
    await answer(request);
    del(set.id).flush({}, { status: 409, statusText: 'Conflict' });
    await settle();

    queue.edit(set.id, { weightKg: 105, reps: 6, seconds: null, rir: 1, isFailure: false });

    http.expectNone((candidate) => candidate.method === 'DELETE');
    await answer(put(set.id), { id: set.id });
    expect(queue.items()).toEqual([]);
  });

  it('brings the server up to date with a change made while the set was on its way', async () => {
    const set = queue.add(newSet())!;
    const request = post();
    queue.edit(set.id, { weightKg: 105, reps: 6, seconds: null, rir: 1, isFailure: false });

    await answer(request);
    const change = put(set.id);
    expect(change.request.body).toEqual({ weightKg: 105, reps: 6, seconds: null, rir: 1, isFailure: false });
    // The server may answer with other values than it was sent (it can set the failure flag itself).
    await answer(change, { id: set.id, isFailure: true });

    http.expectNone(() => true);
    expect(queue.items()).toEqual([]);
  });

  it('sends the newest change when the set changes again during the update', async () => {
    const set = queue.add(newSet())!;
    const request = post();
    queue.edit(set.id, { weightKg: 105, reps: 6, seconds: null, rir: 1, isFailure: false });
    await answer(request);
    const first = put(set.id);
    queue.edit(set.id, { weightKg: 110, reps: 5, seconds: null, rir: 0, isFailure: false });

    await answer(first, { id: set.id });

    const second = put(set.id);
    expect(second.request.body.weightKg).toBe(110);
    await answer(second, { id: set.id });
    expect(queue.items()).toEqual([]);
  });

  /** The first send may have stored the old numbers, and the repeat is answered with them. */
  it('follows a change made after a lost answer with an update', async () => {
    const set = queue.add(newSet())!;
    await fail(post(), 0);

    queue.edit(set.id, { weightKg: 105, reps: 8, seconds: null, rir: 2, isFailure: false });

    const again = post();
    expect(again.request.body.weightKg).toBe(105);
    await answer(again, { weightKg: 100 });
    await answer(put(set.id), { id: set.id });
    expect(queue.items()).toEqual([]);
  });

  it('sends a change made before the first send as part of it, with no update after', async () => {
    queue.add(newSet({ reps: 8 }));
    const waiting = queue.add(newSet({ reps: 7 }))!;
    queue.edit(waiting.id, { weightKg: 90, reps: 12, seconds: null, rir: 3, isFailure: false });

    await answer(post());
    const second = post();
    expect(second.request.body.weightKg).toBe(90);
    await answer(second);

    http.expectNone((request) => request.method === 'PUT');
  });

  it('keeps a set the app was closed on in the middle of sending, and sends it again', async () => {
    const set = queue.add(newSet())!;
    post();
    queue.reset();
    TestBed.resetTestingModule();
    start();

    queue.resume();

    expect(queue.items()[0]).toMatchObject({ id: set.id, attempted: true });
    const again = post();
    expect(again.request.body.id).toBe(set.id);
    await answer(again);
  });

  it('never shows or sends the sets of another account, and keeps them for theirs', async () => {
    queue.add(newSet());
    await fail(post(), 0);

    localStorage.setItem(TOKEN_KEY, tokenOf('someone-else'));
    queue.reset();
    queue.resume();
    await settle();

    expect(queue.items()).toEqual([]);
    http.expectNone(() => true);

    localStorage.setItem(TOKEN_KEY, tokenOf('lifter'));
    queue.resume();
    await answer(post());
    expect(stored()).toEqual([]);
  });

  it('sends nothing when nobody is signed in, and takes no set', () => {
    localStorage.removeItem(TOKEN_KEY);

    expect(queue.add(newSet())).toBeNull();
    http.expectNone(() => true);
  });

  it('keeps the set when the request is cancelled because the sign-in ended', async () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: SessionService, useValue: { addSet: () => EMPTY } }],
    });
    queue = TestBed.inject(SetQueue);
    http = TestBed.inject(HttpTestingController);

    queue.add(newSet());
    await settle();

    expect(queue.items()[0]).toMatchObject({ status: 'pending', attempted: true });
  });

  it('keeps a set in memory, and says so, when the phone will not store it', async () => {
    const full = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('full', 'QuotaExceededError');
    });

    queue.add(newSet());

    expect(queue.unsaved()).toBe(true);
    expect(queue.items()).toHaveLength(1);
    full.mockRestore();
    await answer(post());
    expect(queue.items()).toEqual([]);
    expect(queue.unsaved()).toBe(false);
  });

  it('lets go of a set that a workout read from the server already holds', async () => {
    const set = queue.add(newSet())!;
    await fail(post(), 0);

    queue.reconcile('s1', new Set([set.id]));

    expect(queue.items()).toEqual([]);
  });

  it('keeps a change the server does not have yet, though it has the set', async () => {
    const set = queue.add(newSet())!;
    await fail(post(), 0);
    queue.edit(set.id, { weightKg: 105, reps: 8, seconds: null, rir: 2, isFailure: false });
    await fail(post(), 0);

    queue.reconcile('s1', new Set([set.id]));

    expect(queue.items()).toHaveLength(1);
  });

  it('tells the screen to read again when another tab takes a set off the queue', async () => {
    const set = queue.add(newSet())!;
    await fail(post(), 0);
    const key = `${SET_QUEUE_PREFIX}lifter.${set.id}`;

    localStorage.removeItem(key);
    window.dispatchEvent(new StorageEvent('storage', { key, newValue: null }));

    expect(queue.items()).toEqual([]);
    expect(confirmations).toEqual([{ kind: 'elsewhere', sessionId: 's1' }]);
    expect(queue.confirmationsFor('s1')).toBe(1);
  });

  it('answers whether everything left within the time given', async () => {
    queue.add(newSet());
    const request = post();

    const waiting = queue.flushWithin(10);

    expect(await waiting).toBe(false);
    await answer(request);
    expect(await queue.flushWithin(10)).toBe(true);
  });

  it('throws the waiting sets of the account away when asked to', async () => {
    queue.add(newSet());
    await fail(post(), 0);

    queue.clearAccount();

    expect(queue.items()).toEqual([]);
    expect(stored()).toEqual([]);
  });
});
