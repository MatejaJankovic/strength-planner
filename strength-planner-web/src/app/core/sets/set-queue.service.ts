import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { EmptyError, firstValueFrom, Observable, Subject, timeout } from 'rxjs';
import { SessionService } from '../api/session.service';
import { accountOf, AuthTokenStorage } from '../auth/auth-token-storage';
import { SetLogDto } from '../models/training.models';
import { NewQueuedSet, QueuedSet, SetValues, valuesOf } from './queued-set';
import { SET_QUEUE_PREFIX, SetQueueStorage } from './set-queue-storage';

/** How long one send may hang before it counts as unanswered. */
export const SEND_TIMEOUT_MS = 15_000;

/** The waits between tries while sets cannot be sent; the last one repeats. */
export const RETRY_DELAYS_MS = [5_000, 15_000, 60_000, 300_000];

/** After this many server errors in a row for one set, the lifter may throw it away. */
export const SERVER_ERRORS_BEFORE_DISCARD = 3;

const SEND_LOCK = 'strength-planner.set-queue';
const SEND_LOCK_WAIT_MS = SEND_TIMEOUT_MS + 5_000;

/**
 * What happened to a waiting set, for the screen that shows its workout: the server stored it (`saved`), its
 * deletion went through (`deleted`), or another tab changed the queue and the workout should be read again.
 */
export type SetConfirmation =
  | { kind: 'saved'; sessionId: string; planId: string; set: SetLogDto }
  | { kind: 'deleted'; sessionId: string; planId: string; id: string }
  | { kind: 'elsewhere'; sessionId: string };

type Outcome = 'next' | 'stop';

/**
 * Sets logged on the phone, kept there until the server has them.
 *
 * Every new set goes through here, so there is one path whether or not there is a connection. Sets are sent one
 * at a time in the order they were logged. The id is chosen on the phone: a send that is repeated because its
 * answer was lost finds the set on the server instead of adding it again.
 *
 * Nothing leaves the queue without an answer from the server, except by the lifter's own choice.
 */
@Injectable({ providedIn: 'root' })
export class SetQueue {
  private readonly sessions = inject(SessionService);
  private readonly tokens = inject(AuthTokenStorage);
  private readonly storage = inject(SetQueueStorage);

  private readonly itemsSignal = signal<readonly QueuedSet[]>([]);
  /** The waiting sets of the signed-in account, in the order they will be sent. */
  readonly items = this.itemsSignal.asReadonly();

  /** True while some set is kept only in memory, because the phone refused to store it. */
  readonly unsaved = this.storage.unsaved;

  private readonly sendingSignal = signal(false);
  readonly sending = this.sendingSignal.asReadonly();

  private readonly confirmedSubject = new Subject<SetConfirmation>();
  readonly confirmed$: Observable<SetConfirmation> = this.confirmedSubject.asObservable();

  private readonly confirmationCounts = new Map<string, number>();
  private running: Promise<void> | null = null;
  private askedAgain = false;
  private retryTimer: ReturnType<typeof setTimeout> | null = null;
  private failedDrains = 0;
  private lastOrder = 0;

  constructor() {
    const document = inject(DOCUMENT);
    const view = document.defaultView;
    const online = () => void this.flush();
    const visible = () => {
      if (document.visibilityState === 'visible') {
        void this.flush();
      }
    };
    const otherTab = (event: StorageEvent) => this.followOtherTab(event);
    view?.addEventListener('online', online);
    view?.addEventListener('storage', otherTab);
    document.addEventListener('visibilitychange', visible);
    inject(DestroyRef).onDestroy(() => {
      view?.removeEventListener('online', online);
      view?.removeEventListener('storage', otherTab);
      document.removeEventListener('visibilitychange', visible);
      this.cancelRetry();
    });
  }

  /** Reads the waiting sets of whoever is signed in now and sends them. */
  resume(): void {
    this.failedDrains = 0;
    this.publish();
    void this.flush();
  }

  /**
   * Forgets what is held in view of one sign-in. What is stored on the phone stays: a sign-in that expired must not
   * take the sets with it, and they are sent when the same account signs in again.
   */
  reset(): void {
    this.cancelRetry();
    this.failedDrains = 0;
    this.itemsSignal.set([]);
  }

  /** Throws away the waiting sets of the signed-in account. */
  clearAccount(): void {
    const userId = this.account();
    if (userId) {
      this.storage.removeAll(userId);
    }

    this.publish();
  }

  has(id: string): boolean {
    return this.find(id) !== null;
  }

  /** Null when nobody is signed in: there is then no account the set could be kept for. */
  add(set: NewQueuedSet): QueuedSet | null {
    const userId = this.account();
    if (!userId) {
      return null;
    }

    const loggedAt = Date.now();
    this.lastOrder = Math.max(this.lastOrder + 1, loggedAt * 1000);
    const queued: QueuedSet = {
      ...set,
      id: newId(),
      userId,
      loggedAt,
      order: this.lastOrder,
      revision: 0,
      attempted: false,
      stored: false,
      dirty: false,
      deleted: false,
      status: 'pending',
      reason: null,
      serverErrors: 0,
    };
    this.put(queued);
    void this.flush();
    return queued;
  }

  edit(id: string, values: SetValues): void {
    this.change(id, (set) => ({
      ...set,
      ...valuesOf(values),
      // A set whose deletion the server refused is still there to be changed; changing it takes the deletion back.
      deleted: false,
      revision: set.revision + 1,
      dirty: set.dirty || set.attempted,
      status: 'pending',
      reason: null,
      serverErrors: 0,
    }));
  }

  /** Deletes a waiting set. One the server may already have is removed there too, once it can be reached. */
  remove(id: string): void {
    const set = this.find(id);
    if (!set) {
      return;
    }

    if (!set.attempted) {
      this.drop(set);
      return;
    }

    this.change(id, (current) => ({
      ...current,
      deleted: true,
      revision: current.revision + 1,
      status: 'pending',
      reason: null,
      serverErrors: 0,
    }));
  }

  retry(id: string): void {
    this.change(id, (set) => ({ ...set, status: 'pending', reason: null, serverErrors: 0 }));
  }

  /** Gives a set up. What the server already has stays there. */
  discard(id: string): void {
    const set = this.find(id);
    if (!set) {
      return;
    }

    this.drop(set);
    this.confirmedSubject.next({ kind: 'elsewhere', sessionId: set.sessionId });
    void this.flush();
  }

  /**
   * Removes from the queue what a workout just read from the server already holds. Without this, a set the server
   * stored but whose answer was lost would be sent again after the lifter had deleted it on the screen.
   */
  reconcile(sessionId: string, storedIds: ReadonlySet<string>): void {
    for (const set of this.items()) {
      if (set.sessionId === sessionId && !set.dirty && !set.deleted && storedIds.has(set.id)) {
        this.drop(set);
      }
    }
  }

  /** Grows whenever a set of this workout is confirmed; a read that started before one did may be stale. */
  confirmationsFor(sessionId: string): number {
    return this.confirmationCounts.get(sessionId) ?? 0;
  }

  /** Sends what waits. Safe to call at any time; calls made while sending join the one under way. */
  flush(): Promise<void> {
    if (this.running) {
      this.askedAgain = true;
      return this.running;
    }

    const run = this.exclusively(() => this.drain())
      .catch(() => undefined)
      .then(() => {
        this.running = null;
        this.sendingSignal.set(false);
        if (this.askedAgain) {
          this.askedAgain = false;
          return this.flush();
        }

        return undefined;
      });
    this.running = run;
    return run;
  }

  /** Tries to send everything within the given time; true when nothing is left waiting. */
  async flushWithin(milliseconds: number): Promise<boolean> {
    let timer: ReturnType<typeof setTimeout> | undefined;
    await Promise.race([
      this.flush(),
      new Promise<void>((resolve) => (timer = setTimeout(resolve, milliseconds))),
    ]);
    clearTimeout(timer);
    return this.items().length === 0;
  }

  private async drain(): Promise<void> {
    this.cancelRetry();
    for (;;) {
      const userId = this.account();
      const next = userId ? this.storage.list(userId).find((set) => set.status === 'pending') : undefined;
      if (!next) {
        return;
      }

      this.sendingSignal.set(true);
      if ((await this.send(next)) === 'stop') {
        return;
      }
    }
  }

  /** One step for one set: the next thing the server has to be told about it. */
  private async send(set: QueuedSet): Promise<Outcome> {
    // Another tab may have signed in to another account between reading the list and sending.
    if (set.userId !== this.account()) {
      return 'stop';
    }

    if (set.deleted && !set.attempted) {
      this.drop(set);
      return 'next';
    }

    if (!set.stored) {
      return this.sendNew(set);
    }

    return set.deleted ? this.sendDeletion(set) : this.sendChange(set);
  }

  private async sendNew(set: QueuedSet): Promise<Outcome> {
    // Written down before the request leaves: if the app is closed while it is under way, the server may have it.
    this.put({ ...set, attempted: true });

    let saved: SetLogDto;
    try {
      saved = await this.answer(
        this.sessions.addSet(set.planId, {
          ...valuesOf(set),
          id: set.id,
          exerciseId: set.exerciseId,
          ageSeconds: Math.max(0, Math.round((Date.now() - set.loggedAt) / 1000)),
        }),
      );
    } catch (error) {
      return this.failed(set.id, error);
    }

    const now = this.find(set.id);
    if (!now) {
      return this.storedAfterAll(set, saved);
    }

    this.answered();
    if (now.deleted || now.dirty) {
      // The server has an older version; the next step brings it up to date.
      this.put({ ...now, stored: true, serverErrors: 0 });
      return 'next';
    }

    this.confirm({ kind: 'saved', sessionId: now.sessionId, planId: now.planId, set: saved });
    this.drop(now);
    return 'next';
  }

  private async sendChange(set: QueuedSet): Promise<Outcome> {
    let saved: SetLogDto;
    try {
      saved = await this.answer(this.sessions.updateSet(set.id, valuesOf(set)));
    } catch (error) {
      return this.failed(set.id, error);
    }

    const now = this.find(set.id);
    if (!now) {
      return this.storedAfterAll(set, saved);
    }

    this.answered();
    if (now.revision === set.revision) {
      this.confirm({ kind: 'saved', sessionId: now.sessionId, planId: now.planId, set: saved });
      this.drop(now);
    }

    return 'next';
  }

  /**
   * The server stored a set that is no longer in the queue: it was given up while the send was under way. The
   * screen is told, or the set would be on the server and not on it, and might be logged again.
   */
  private storedAfterAll(set: QueuedSet, saved: SetLogDto): Outcome {
    if (set.userId === this.account()) {
      this.confirm({ kind: 'saved', sessionId: set.sessionId, planId: set.planId, set: saved });
    }

    return 'next';
  }

  private async sendDeletion(set: QueuedSet): Promise<Outcome> {
    try {
      await this.answer(this.sessions.deleteSet(set.id));
    } catch (error) {
      // Already gone is what was asked for.
      if (!(error instanceof HttpErrorResponse && error.status === 404)) {
        return this.failed(set.id, error);
      }
    }

    this.answered();
    this.confirm({ kind: 'deleted', sessionId: set.sessionId, planId: set.planId, id: set.id });
    this.drop(set);
    return 'next';
  }

  private failed(id: string, error: unknown): Outcome {
    // A request cancelled because the sign-in ended answers nothing at all.
    if (error instanceof EmptyError) {
      return 'stop';
    }

    const set = this.find(id);
    if (!set) {
      return 'next';
    }

    const status = error instanceof HttpErrorResponse ? error.status : 0;
    if (status === 401 || status === 403) {
      return 'stop';
    }

    if (status === 400 || status === 404 || status === 409) {
      if (set.deleted && !set.stored) {
        // The server looks for a repeated set before it refuses anything, so it does not have this one.
        this.drop(set);
      } else {
        this.put({ ...set, status: 'rejected', reason: reasonFor(status) });
      }

      return 'next';
    }

    // No answer, a busy server or a broken one: the order of the sets is kept, and all of them wait.
    this.put({ ...set, serverErrors: status >= 500 ? set.serverErrors + 1 : set.serverErrors });
    this.scheduleRetry();
    return 'stop';
  }

  private answer<T>(request: Observable<T>): Promise<T> {
    // Ends without a value (and so with an `EmptyError`) only when the request was cancelled.
    return firstValueFrom(request.pipe(timeout(SEND_TIMEOUT_MS)));
  }

  private answered(): void {
    this.failedDrains = 0;
  }

  private confirm(confirmation: SetConfirmation): void {
    this.confirmationCounts.set(
      confirmation.sessionId,
      this.confirmationsFor(confirmation.sessionId) + 1,
    );
    this.confirmedSubject.next(confirmation);
  }

  private scheduleRetry(): void {
    this.cancelRetry();
    const delay = RETRY_DELAYS_MS[Math.min(this.failedDrains, RETRY_DELAYS_MS.length - 1)];
    this.failedDrains++;
    this.retryTimer = setTimeout(() => void this.flush(), delay);
  }

  private cancelRetry(): void {
    if (this.retryTimer !== null) {
      clearTimeout(this.retryTimer);
      this.retryTimer = null;
    }
  }

  private account(): string | null {
    return accountOf(this.tokens.accessToken());
  }

  private find(id: string): QueuedSet | null {
    const userId = this.account();
    return userId ? this.storage.get(userId, id) : null;
  }

  private put(set: QueuedSet): void {
    this.storage.put(set);
    this.publish();
  }

  private change(id: string, update: (set: QueuedSet) => QueuedSet): void {
    const set = this.find(id);
    if (!set) {
      return;
    }

    this.put(update(set));
    void this.flush();
  }

  private drop(set: QueuedSet): void {
    this.storage.remove(set.userId, set.id);
    this.publish();
  }

  private publish(): void {
    const userId = this.account();
    this.itemsSignal.set(userId ? this.storage.list(userId) : []);
  }

  private followOtherTab(event: StorageEvent): void {
    const userId = this.account();
    if (!userId || (event.key !== null && !event.key.startsWith(`${SET_QUEUE_PREFIX}${userId}.`))) {
      return;
    }

    const before = this.items();
    this.publish();
    const left = new Set(this.items().map((set) => set.id));
    // A set that left the queue in another tab is on the server now, or was given up there.
    for (const sessionId of new Set(before.filter((set) => !left.has(set.id)).map((set) => set.sessionId))) {
      this.confirm({ kind: 'elsewhere', sessionId });
    }
  }

  private async exclusively(work: () => Promise<void>): Promise<void> {
    const locks: LockManager | undefined = globalThis.navigator?.locks;
    if (!locks) {
      return work();
    }

    // Tabs take turns, so one set is not sent twice side by side. The wait is bounded: a tab the phone has put to
    // sleep while it holds the lock must not stop the others for good.
    const waiting = new AbortController();
    const deadline = setTimeout(() => waiting.abort(), SEND_LOCK_WAIT_MS);
    try {
      await locks.request(SEND_LOCK, { signal: waiting.signal }, () => {
        clearTimeout(deadline);
        return work();
      });
    } catch (error) {
      if (!waiting.signal.aborted) {
        throw error;
      }

      this.scheduleRetry();
    } finally {
      clearTimeout(deadline);
    }
  }
}

function reasonFor(status: number): string {
  switch (status) {
    case 404:
      return 'Vežba ili trening više ne postoji.';
    case 409:
      return 'Trening se više ne može menjati ili je vežba zamenjena.';
    default:
      return 'Server nije prihvatio vrednosti serije. Osveži stranu i upiši je ponovo.';
  }
}

/** `randomUUID` needs a secure context; the same id is built by hand where the page is not one. */
function newId(): string {
  if (typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }

  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}
