import { Location } from '@angular/common';
import { DestroyRef, DOCUMENT, inject, Injectable } from '@angular/core';
import { AuthService } from './auth.service';
import { AuthTokenStorage } from './auth-token-storage';
import { LastActivity } from './last-activity';
import { PUBLIC_PAGES } from './public-pages';

/**
 * Minutes without a touch after which the device signs out. The server keeps a session four hours
 * after its last refresh (`RefreshTokenPolicy.DefaultIdleMinutes`), longer on purpose, because a workout
 * without signal sends it nothing; `SessionLifetimeTests` keeps this number equal to the server's
 * `SignOutAfterIdleMinutes`.
 */
export const IDLE_SIGN_OUT_MINUTES = 60;
export const IDLE_SIGN_OUT_MS = IDLE_SIGN_OUT_MINUTES * 60_000;

/** A touch is written at most this often: every tap of a set would otherwise write storage. */
export const ACTIVITY_WRITE_INTERVAL_MS = 30_000;

/** How often an open, untouched screen is checked. */
export const IDLE_CHECK_INTERVAL_MS = 60_000;

/**
 * What counts as use. `wheel` is there for a desktop: scrolling a long screen with the mouse wheel or a
 * trackpad fires none of the others. On a phone every scroll starts with a touch.
 */
export const ACTIVITY_EVENTS = ['pointerdown', 'keydown', 'touchstart', 'wheel'] as const;

/**
 * Signs the device out after an hour without use.
 *
 * The sign-in used to last thirty days, and clearing the phone's cache does not touch `localStorage`,
 * so an installed app opened the next day was still signed in and back on the last screen. The owner
 * asked for a sign-in that ends when the app is left alone for an hour, during a workout too: the sets
 * are on the server, and the ones still waiting on the phone are kept per account and sent after the
 * next sign-in.
 *
 * Time is read from the clock, never from a timer alone: a phone that was locked or had the app in
 * the background did not run timers, so the check runs again whenever the app comes back to the
 * front, at start, on every touch before the touch counts, and once a minute while it is open.
 *
 * Signing out goes through `AuthService.logout()`, which also ends the session on the server. After
 * signing in again the lifter lands on Trening (`/workout`), not on the screen they left: at start the
 * address is replaced with `/login` before the router reads it, so the guard has no `returnUrl` to
 * hand on.
 */
@Injectable({ providedIn: 'root' })
export class IdleSignOut {
  private readonly document = inject(DOCUMENT);
  private readonly location = inject(Location);
  private readonly auth = inject(AuthService);
  private readonly tokens = inject(AuthTokenStorage);
  private readonly lastActivity = inject(LastActivity);

  private started = false;

  constructor() {
    const view = this.document.defaultView;
    const onActivity = () => this.noteActivity();
    const onReturn = () => {
      if (this.document.visibilityState !== 'hidden') {
        this.checkNow();
      }
    };

    for (const type of ACTIVITY_EVENTS) {
      this.document.addEventListener(type, onActivity, { capture: true, passive: true });
    }
    this.document.addEventListener('visibilitychange', onReturn);
    view?.addEventListener('pageshow', onReturn);
    view?.addEventListener('focus', onReturn);
    const timer = view?.setInterval(() => this.checkNow(), IDLE_CHECK_INTERVAL_MS);

    inject(DestroyRef).onDestroy(() => {
      for (const type of ACTIVITY_EVENTS) {
        this.document.removeEventListener(type, onActivity, { capture: true });
      }
      this.document.removeEventListener('visibilitychange', onReturn);
      view?.removeEventListener('pageshow', onReturn);
      view?.removeEventListener('focus', onReturn);
      if (timer !== undefined) {
        view?.clearInterval(timer);
      }
    });
  }

  /**
   * The check at start, from the app initializer, before the router's first navigation. The address
   * of a protected page is replaced with `/login`, so the guard does not carry the old screen along as
   * the page to return to.
   */
  start(): void {
    if (this.started) {
      return;
    }
    this.started = true;

    if (this.isOverdue()) {
      const path = this.location.path();
      if (!PUBLIC_PAGES.some((page) => path.startsWith(page))) {
        this.location.replaceState('/login');
      }
      this.auth.logout();
    }
  }

  /** Signs out if the device has been left alone too long; otherwise does nothing. */
  checkNow(): void {
    if (this.isOverdue()) {
      this.auth.logout();
    }
  }

  private isOverdue(): boolean {
    if (!this.tokens.accessToken()) {
      return false;
    }

    // No time at all is a sign-in from before this limit existed: it is signed out once.
    const last = this.lastActivity.read();
    return last === null || Date.now() - last >= IDLE_SIGN_OUT_MS;
  }

  /** A touch counts only after the check: the first tap on a phone left alone for hours must not revive it. */
  private noteActivity(): void {
    if (!this.tokens.accessToken()) {
      return;
    }

    if (this.isOverdue()) {
      this.auth.logout();
      return;
    }

    const now = Date.now();
    const last = this.lastActivity.read();
    if (last === null || now - last >= ACTIVITY_WRITE_INTERVAL_MS) {
      this.lastActivity.record(now);
    }
  }
}
