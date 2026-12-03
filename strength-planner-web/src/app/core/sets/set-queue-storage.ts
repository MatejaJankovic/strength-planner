import { Injectable, signal } from '@angular/core';
import { QueuedSet } from './queued-set';

export const SET_QUEUE_PREFIX = 'strength-planner.set-queue.';

/**
 * The waiting sets on the phone, one `localStorage` entry each: a list kept in one entry and written back from
 * memory would lose what another tab added in between. Entries carry the account in their key, so one account
 * never reads or sends another's.
 *
 * When the phone refuses to store (full, or a private window), the set is kept in memory and `unsaved` says so:
 * it must not be shown as safe when it is not.
 */
@Injectable({ providedIn: 'root' })
export class SetQueueStorage {
  private readonly memory = new Map<string, QueuedSet>();

  private readonly unsavedSignal = signal(false);
  readonly unsaved = this.unsavedSignal.asReadonly();

  list(userId: string): QueuedSet[] {
    const found = new Map<string, QueuedSet>();
    const prefix = this.prefixOf(userId);
    for (const key of this.keys(prefix)) {
      const set = this.parse(localStorage.getItem(key));
      if (set) {
        found.set(key, set);
      }
    }

    for (const [key, set] of this.memory) {
      if (key.startsWith(prefix)) {
        found.set(key, set);
      }
    }

    return [...found.values()].sort((first, second) => first.order - second.order);
  }

  get(userId: string, id: string): QueuedSet | null {
    const key = this.prefixOf(userId) + id;
    return this.memory.get(key) ?? this.parse(this.read(key));
  }

  put(set: QueuedSet): void {
    const key = this.prefixOf(set.userId) + set.id;
    try {
      localStorage.setItem(key, JSON.stringify(set));
      this.memory.delete(key);
    } catch {
      this.memory.set(key, set);
    }

    this.unsavedSignal.set(this.memory.size > 0);
  }

  remove(userId: string, id: string): void {
    const key = this.prefixOf(userId) + id;
    this.memory.delete(key);
    try {
      localStorage.removeItem(key);
    } catch {
      // Nothing was stored that could be removed.
    }

    this.unsavedSignal.set(this.memory.size > 0);
  }

  removeAll(userId: string): void {
    for (const set of this.list(userId)) {
      this.remove(userId, set.id);
    }
  }

  private prefixOf(userId: string): string {
    return `${SET_QUEUE_PREFIX}${userId}.`;
  }

  private keys(prefix: string): string[] {
    try {
      const keys: string[] = [];
      for (let index = 0; index < localStorage.length; index++) {
        const key = localStorage.key(index);
        if (key?.startsWith(prefix)) {
          keys.push(key);
        }
      }
      return keys;
    } catch {
      return [];
    }
  }

  private read(key: string): string | null {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  }

  private parse(text: string | null): QueuedSet | null {
    if (!text) {
      return null;
    }

    try {
      const value = JSON.parse(text) as Partial<QueuedSet> | null;
      return value && typeof value.id === 'string' && typeof value.planId === 'string'
        ? (value as QueuedSet)
        : null;
    } catch {
      return null;
    }
  }
}
