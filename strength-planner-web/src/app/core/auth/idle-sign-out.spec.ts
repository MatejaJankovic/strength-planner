import { Location } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationInitStatus } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { AuthTokenStorage } from './auth-token-storage';
import { IDLE_CHECK_INTERVAL_MS, IDLE_SIGN_OUT_MS, IdleSignOut } from './idle-sign-out';
import { LAST_ACTIVITY_KEY, LastActivity } from './last-activity';
import { SET_QUEUE_PREFIX } from '../sets/set-queue-storage';
import { appConfig } from '../../app.config';

const MINUTE = 60_000;

function tokenFor(userId: string): string {
  const payload = btoa(JSON.stringify({ sub: userId })).replace(/=+$/, '');
  return `header.${payload}.signature`;
}

/**
 * The owner's complaint: the installed app, opened the next day after clearing the phone's cache, was
 * still signed in and back on the last screen. These tests hold the rule that replaced the thirty days:
 * an hour without a touch signs the device out, on the server too, and sends the lifter to sign in
 * without remembering the screen that was open.
 */
describe('IdleSignOut', () => {
  let http: HttpTestingController;
  let tokens: AuthTokenStorage;
  let lastActivity: LastActivity;
  let router: Router;

  beforeEach(() => {
    localStorage.clear();
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2026-12-17T10:00:00Z'));

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', children: [] },
          { path: 'privacy', children: [] },
        ]),
      ],
    });

    http = TestBed.inject(HttpTestingController);
    tokens = TestBed.inject(AuthTokenStorage);
    lastActivity = TestBed.inject(LastActivity);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  function signedInMinutesAgo(minutes: number): void {
    tokens.save(tokenFor('lifter'), 'refresh-token');
    lastActivity.record(Date.now() - minutes * MINUTE);
  }

  function returnToTheApp(): void {
    document.dispatchEvent(new Event('visibilitychange'));
  }

  /** Each way a browser says the app is in front again: unlocked phone, page restored from the back-forward cache, window focused. */
  const RETURNS: ReadonlyArray<[string, () => void]> = [
    ['visibilitychange', () => document.dispatchEvent(new Event('visibilitychange'))],
    ['pageshow', () => window.dispatchEvent(new Event('pageshow'))],
    ['focus', () => window.dispatchEvent(new Event('focus'))],
  ];

  function expectSignedOutOnTheServer(): void {
    const logout = http.expectOne((request) => request.url.endsWith('/auth/logout'));
    expect(logout.request.body).toEqual({ refreshToken: 'refresh-token' });
    logout.flush(null);
  }

  it.each(RETURNS)('checks the hour when the app comes back to the front (%s)', (_name, comeBack) => {
    signedInMinutesAgo(61);
    TestBed.inject(IdleSignOut);

    comeBack();

    expect(tokens.accessToken()).toBeNull();
    expectSignedOutOnTheServer();
  });

  // Written out, not read from ACTIVITY_EVENTS: dropping an event from the constant must fail here.
  it.each(['pointerdown', 'keydown', 'touchstart', 'wheel'])('counts %s as use', (type) => {
    signedInMinutesAgo(50);
    TestBed.inject(IdleSignOut);

    document.dispatchEvent(new Event(type));
    vi.advanceTimersByTime(55 * MINUTE);
    returnToTheApp();

    expect(tokens.accessToken()).not.toBeNull();
  });

  it('signs out after an hour without a touch, on the server too', () => {
    signedInMinutesAgo(61);
    const navigate = vi.spyOn(router, 'navigate');
    TestBed.inject(IdleSignOut);

    returnToTheApp();

    expect(tokens.accessToken()).toBeNull();
    expect(localStorage.getItem(LAST_ACTIVITY_KEY)).toBeNull();
    expectSignedOutOnTheServer();
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });

  it('stays signed in at 59 minutes', () => {
    signedInMinutesAgo(59);
    TestBed.inject(IdleSignOut);

    returnToTheApp();

    expect(tokens.accessToken()).not.toBeNull();
    http.expectNone((request) => request.url.endsWith('/auth/logout'));
  });

  it('counts a touch as use, so the hour starts again', () => {
    signedInMinutesAgo(50);
    TestBed.inject(IdleSignOut);

    document.dispatchEvent(new Event('pointerdown'));
    vi.advanceTimersByTime(55 * MINUTE);
    returnToTheApp();

    expect(tokens.accessToken()).not.toBeNull();
  });

  it('does not let the first touch after hours revive the sign-in', () => {
    signedInMinutesAgo(120);
    TestBed.inject(IdleSignOut);

    document.dispatchEvent(new Event('pointerdown'));

    expect(tokens.accessToken()).toBeNull();
    expectSignedOutOnTheServer();
  });

  it('signs out an open screen nobody touches, without waiting for the app to come back', () => {
    signedInMinutesAgo(0);
    TestBed.inject(IdleSignOut);

    vi.advanceTimersByTime(IDLE_SIGN_OUT_MS - IDLE_CHECK_INTERVAL_MS);
    expect(tokens.accessToken()).not.toBeNull();

    vi.advanceTimersByTime(IDLE_CHECK_INTERVAL_MS);
    expect(tokens.accessToken()).toBeNull();
    expectSignedOutOnTheServer();
  });

  it('keeps this tab signed in when the lifter uses another one', () => {
    signedInMinutesAgo(61);
    TestBed.inject(IdleSignOut);

    // Another tab writes the shared time; this one reads it at its next check.
    localStorage.setItem(LAST_ACTIVITY_KEY, String(Date.now() - 5 * MINUTE));
    returnToTheApp();

    expect(tokens.accessToken()).not.toBeNull();
  });

  it('signs out once a sign-in from before the limit, which has no time stored', () => {
    tokens.save(tokenFor('lifter'), 'refresh-token');
    TestBed.inject(IdleSignOut);

    returnToTheApp();

    expect(tokens.accessToken()).toBeNull();
    expectSignedOutOnTheServer();
  });

  it('does nothing when nobody is signed in', () => {
    lastActivity.record(Date.now() - 5 * IDLE_SIGN_OUT_MS);
    // A page that is neither public nor the login page, where ending a session would navigate away.
    vi.spyOn(TestBed.inject(Location), 'path').mockReturnValue('/register');
    const navigate = vi.spyOn(router, 'navigate');
    let ended = false;
    TestBed.inject(AuthService).sessionEnded$.subscribe(() => (ended = true));
    TestBed.inject(IdleSignOut);

    returnToTheApp();
    document.dispatchEvent(new Event('pointerdown'));
    vi.advanceTimersByTime(IDLE_CHECK_INTERVAL_MS);

    http.expectNone((request) => request.url.endsWith('/auth/logout'));
    expect(navigate).not.toHaveBeenCalled();
    expect(ended).toBe(false);
  });

  describe('at start', () => {
    it('replaces the address of the old screen, so signing in again opens Trening', () => {
      signedInMinutesAgo(61);
      const location = TestBed.inject(Location);
      vi.spyOn(location, 'path').mockReturnValue('/workout/session/42');
      const replaceState = vi.spyOn(location, 'replaceState');

      TestBed.inject(IdleSignOut).start();

      expect(replaceState).toHaveBeenCalledWith('/login');
      expect(tokens.accessToken()).toBeNull();
      expectSignedOutOnTheServer();
    });

    it('leaves a public page where it is', () => {
      signedInMinutesAgo(61);
      const location = TestBed.inject(Location);
      vi.spyOn(location, 'path').mockReturnValue('/privacy');
      const replaceState = vi.spyOn(location, 'replaceState');

      TestBed.inject(IdleSignOut).start();

      expect(replaceState).not.toHaveBeenCalled();
      expect(tokens.accessToken()).toBeNull();
      expectSignedOutOnTheServer();
    });

    it('leaves a recent sign-in and the address alone', () => {
      signedInMinutesAgo(10);
      const replaceState = vi.spyOn(TestBed.inject(Location), 'replaceState');

      TestBed.inject(IdleSignOut).start();

      expect(replaceState).not.toHaveBeenCalled();
      expect(tokens.accessToken()).not.toBeNull();
    });
  });

  it('starts the hour at sign-in, whatever time the previous sign-in left behind', () => {
    lastActivity.record(Date.now() - 3 * IDLE_SIGN_OUT_MS);
    TestBed.inject(IdleSignOut);
    const auth = TestBed.inject(AuthService);

    auth.login({ email: 'a@b.rs', password: 'lozinka' }).subscribe();
    http.expectOne((request) => request.url.endsWith('/auth/login')).flush({
      token: tokenFor('lifter'),
      refreshToken: 'refresh-token',
      userId: 'lifter',
      email: 'a@b.rs',
      expiresAt: new Date().toISOString(),
    });
    returnToTheApp();

    expect(tokens.accessToken()).not.toBeNull();
    expect(lastActivity.read()).toBe(Date.now());
  });

  it('keeps the sets still waiting on the phone for the same account', () => {
    signedInMinutesAgo(61);
    const queued = `${SET_QUEUE_PREFIX}lifter.set-1`;
    localStorage.setItem(queued, '{"id":"set-1"}');
    TestBed.inject(IdleSignOut);

    returnToTheApp();

    expect(tokens.accessToken()).toBeNull();
    expectSignedOutOnTheServer();
    expect(localStorage.getItem(queued)).toBe('{"id":"set-1"}');
  });

  it('keeps the time in memory when the phone refuses to store it', () => {
    tokens.save(tokenFor('lifter'), 'refresh-token');
    const setItem = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('full', 'QuotaExceededError');
    });
    lastActivity.record(Date.now());
    setItem.mockRestore();
    TestBed.inject(IdleSignOut);

    returnToTheApp();

    expect(tokens.accessToken()).not.toBeNull();
  });
});

/**
 * Nothing but the app initializer creates the service, so a suite that only tests the service would stay
 * green with the initializer gone and no sign-out ever happening (round 19: the wake lock effect).
 */
describe('IdleSignOut in the app', () => {
  it('is started by the app initializer, before anything is shown', async () => {
    localStorage.clear();
    const start = vi.spyOn(IdleSignOut.prototype, 'start');
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });

    await TestBed.inject(ApplicationInitStatus).donePromise;

    expect(start).toHaveBeenCalledTimes(1);
    start.mockRestore();
  });
});
