import { Injectable } from '@angular/core';

export const LAST_ACTIVITY_KEY = 'strength-planner.last-activity';

/**
 * When this device was last used while signed in, as milliseconds since the epoch.
 *
 * Kept in `localStorage`, not in memory: tabs share it, so a touch in one keeps the others signed in, and
 * it outlives the app being closed, which is the case the limit is for. Only a time is stored, nothing
 * about the account.
 *
 * When the phone refuses to store (full, or a private window), the time is kept in memory instead. A
 * missing time counts as long ago (`IdleSignOut`), so without the fallback a phone that cannot store
 * would sign out on every check.
 */
@Injectable({ providedIn: 'root' })
export class LastActivity {
  private fallback: number | null = null;

  read(): number | null {
    let stored: string | null = null;
    try {
      stored = localStorage.getItem(LAST_ACTIVITY_KEY);
    } catch {
      // Storage not readable: only the memory copy is left.
    }

    const parsed = stored === null ? NaN : Number(stored);
    return Number.isFinite(parsed) ? parsed : this.fallback;
  }

  record(at: number): void {
    this.fallback = at;
    try {
      localStorage.setItem(LAST_ACTIVITY_KEY, String(at));
    } catch {
      // Kept in memory above.
    }
  }

  clear(): void {
    this.fallback = null;
    try {
      localStorage.removeItem(LAST_ACTIVITY_KEY);
    } catch {
      // Nothing stored to remove.
    }
  }
}
