import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { authInterceptor, SESSION_ENDED_REASON } from './auth.interceptor';
import { AuthResponse } from './auth.models';
import { RefreshCoordinator } from './refresh-coordinator';
import { SessionStore } from './session-store';

const auth = (token: string): AuthResponse => ({
  user: { id: '1', fullName: 'Ann', email: 'a@b.co' },
  accessToken: token,
  tokenType: 'Bearer',
  expiresIn: 3600,
});

describe('authInterceptor', () => {
  let http: HttpClient;
  let ctrl: HttpTestingController;
  let store: SessionStore;
  let refresh: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    refresh = vi.fn();
    navigate = vi.fn().mockResolvedValue(true);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: RefreshCoordinator, useValue: { refresh } },
        { provide: Router, useValue: { navigate } },
      ],
    });
    http = TestBed.inject(HttpClient);
    ctrl = TestBed.inject(HttpTestingController);
    store = TestBed.inject(SessionStore);
    store.set(auth('old'));
  });

  it('adds the bearer token to API calls', () => {
    http.get('/api/expenses').subscribe();
    expect(ctrl.expectOne('/api/expenses').request.headers.get('Authorization')).toBe('Bearer old');
  });

  it('does not add a token to auth endpoints', () => {
    http.post('/api/auth/login', {}).subscribe();
    expect(ctrl.expectOne('/api/auth/login').request.headers.has('Authorization')).toBe(false);
  });

  it('does not touch non-API requests', () => {
    http.get('/assets/x.json').subscribe();
    expect(ctrl.expectOne('/assets/x.json').request.headers.has('Authorization')).toBe(false);
  });

  it('on 401 refreshes once and repeats the request with the new token', async () => {
    refresh.mockImplementation(async () => {
      store.set(auth('new'));
      return 'ok';
    });
    let result: unknown;
    http.get('/api/expenses').subscribe((r) => (result = r));
    ctrl.expectOne('/api/expenses').flush({}, { status: 401, statusText: 'Unauthorized' });
    await vi.waitFor(() => expect(ctrl.match('/api/expenses').length).toBeGreaterThanOrEqual(0));
    const retry = await vi.waitFor(() => ctrl.expectOne('/api/expenses'));
    expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
    retry.flush({ done: true });
    expect(result).toEqual({ done: true });
    expect(refresh).toHaveBeenCalledTimes(1);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('does not loop: a second 401 after a successful refresh is returned to the caller', async () => {
    refresh.mockResolvedValue('ok');
    let status = 0;
    http.get('/api/expenses').subscribe({ error: (e) => (status = e.status) });
    ctrl.expectOne('/api/expenses').flush({}, { status: 401, statusText: 'x' });
    const retry = await vi.waitFor(() => ctrl.expectOne('/api/expenses'));
    retry.flush({}, { status: 401, statusText: 'x' });
    expect(status).toBe(401);
    expect(refresh).toHaveBeenCalledTimes(1);
    ctrl.verify();
  });

  it('when the session has ended: clears state and goes to login with the session-ended reason', async () => {
    refresh.mockResolvedValue('ended');
    let status = 0;
    http.get('/api/expenses').subscribe({ error: (e) => (status = e.status) });
    ctrl.expectOne('/api/expenses').flush({}, { status: 401, statusText: 'x' });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalled());
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: { reason: SESSION_ENDED_REASON } });
    expect(store.isAuthenticated()).toBe(false);
    expect(status).toBe(401);
  });

  it('a temporary refresh failure does not log the user out', async () => {
    refresh.mockResolvedValue('unavailable');
    http.get('/api/expenses').subscribe({ error: () => undefined });
    ctrl.expectOne('/api/expenses').flush({}, { status: 401, statusText: 'x' });
    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
    await Promise.resolve();
    expect(navigate).not.toHaveBeenCalled();
    expect(store.isAuthenticated()).toBe(true);
  });

  it('passes non-401 errors through without refreshing', () => {
    let status = 0;
    http.get('/api/expenses').subscribe({ error: (e) => (status = e.status) });
    ctrl.expectOne('/api/expenses').flush({}, { status: 500, statusText: 'x' });
    expect(status).toBe(500);
    expect(refresh).not.toHaveBeenCalled();
  });
});
