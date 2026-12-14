import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthResponse } from './auth.models';
import { RACE_RETRY_MS, REFRESH_URL, RefreshCoordinator } from './refresh-coordinator';
import { SessionStore } from './session-store';

const ok = (token = 'new'): AuthResponse => ({
  user: { id: '1', fullName: 'Ann', email: 'a@b.co' },
  accessToken: token,
  tokenType: 'Bearer',
  expiresIn: 3600,
});
const race = { error: { code: 'REFRESH_IN_PROGRESS', message: 'x' } };

describe('RefreshCoordinator', () => {
  let coordinator: RefreshCoordinator;
  let http: HttpTestingController;
  let store: SessionStore;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    coordinator = TestBed.inject(RefreshCoordinator);
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(SessionStore);
  });
  afterEach(() => {
    coordinator.cancel();
    vi.useRealTimers();
  });

  it('shares one in-flight call between simultaneous callers', async () => {
    const a = coordinator.refresh();
    const b = coordinator.refresh();
    const req = http.expectOne(REFRESH_URL); // exactly one
    req.flush(ok());
    expect(await a).toBe('ok');
    expect(await b).toBe('ok');
    expect(store.accessToken()).toBe('new');
  });

  it('allows a new call after the previous one finished', async () => {
    const first = coordinator.refresh();
    http.expectOne(REFRESH_URL).flush(ok('one'));
    await first;
    const second = coordinator.refresh();
    http.expectOne(REFRESH_URL).flush(ok('two'));
    await second;
    expect(store.accessToken()).toBe('two');
  });

  it('401 ends the session and clears state', async () => {
    store.set(ok());
    const p = coordinator.refresh();
    http.expectOne(REFRESH_URL).flush({ error: { code: 'UNAUTHENTICATED' } }, { status: 401, statusText: 'x' });
    expect(await p).toBe('ended');
    expect(store.isAuthenticated()).toBe(false);
  });

  it('retries once on 409 REFRESH_IN_PROGRESS and then succeeds', async () => {
    const p = coordinator.refresh();
    http.expectOne(REFRESH_URL).flush(race, { status: 409, statusText: 'Conflict' });
    await vi.advanceTimersByTimeAsync(RACE_RETRY_MS);
    http.expectOne(REFRESH_URL).flush(ok());
    expect(await p).toBe('ok');
  });

  it('gives up after the single retry and reports unavailable, without ending the session', async () => {
    store.set(ok('keep'));
    const p = coordinator.refresh();
    http.expectOne(REFRESH_URL).flush(race, { status: 409, statusText: 'Conflict' });
    await vi.advanceTimersByTimeAsync(RACE_RETRY_MS);
    http.expectOne(REFRESH_URL).flush(race, { status: 409, statusText: 'Conflict' });
    expect(await p).toBe('unavailable');
    expect(store.accessToken()).toBe('keep');
  });

  it.each([503, 500, 0])('status %s is unavailable and keeps the session', async (status) => {
    store.set(ok('keep'));
    const p = coordinator.refresh();
    http.expectOne(REFRESH_URL).flush(null, { status, statusText: 'x' });
    expect(await p).toBe('unavailable');
    expect(store.isAuthenticated()).toBe(true);
  });

  it('a 409 without the REFRESH_IN_PROGRESS code is not retried', async () => {
    const p = coordinator.refresh();
    http.expectOne(REFRESH_URL).flush({ error: { code: 'OTHER' } }, { status: 409, statusText: 'Conflict' });
    expect(await p).toBe('unavailable');
    http.verify();
  });

  it('refreshes before expiry on a timer', async () => {
    store.set(ok());
    coordinator.scheduleFor(3600);
    await vi.advanceTimersByTimeAsync((3600 - 120) * 1000 - 1);
    http.expectNone(REFRESH_URL);
    await vi.advanceTimersByTimeAsync(2);
    http.expectOne(REFRESH_URL).flush(ok('timer'));
    await vi.advanceTimersByTimeAsync(0);
    expect(store.accessToken()).toBe('timer');
  });

  it('keeps retrying later after a temporary failure on the timer', async () => {
    store.set(ok());
    coordinator.scheduleFor(300);
    await vi.advanceTimersByTimeAsync(180_000);
    http.expectOne(REFRESH_URL).flush(null, { status: 503, statusText: 'x' });
    await vi.advanceTimersByTimeAsync(30_000);
    http.expectOne(REFRESH_URL).flush(ok('later'));
    await vi.advanceTimersByTimeAsync(0);
    expect(store.accessToken()).toBe('later');
  });
});
