import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from '../http/api-error';
import { AuthService } from './auth.service';
import { RefreshCoordinator } from './refresh-coordinator';
import { SessionStore } from './session-store';

const body = {
  user: { id: '1', fullName: 'Ann', email: 'a@b.co' },
  accessToken: 'tok',
  tokenType: 'Bearer',
  expiresIn: 3600,
};

describe('AuthService', () => {
  let service: AuthService;
  let http: HttpTestingController;
  let store: SessionStore;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    service = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(SessionStore);
  });
  afterEach(() => TestBed.inject(RefreshCoordinator).cancel());

  it('register stores the session', async () => {
    const p = service.register({ fullName: 'Ann', email: 'a@b.co', password: 'abcdefg1', confirmPassword: 'abcdefg1' });
    const req = http.expectOne('/api/auth/register');
    expect(req.request.body.password).toBe('abcdefg1');
    req.flush(body, { status: 201, statusText: 'Created' });
    await p;
    expect(service.isAuthenticated()).toBe(true);
    expect(store.accessToken()).toBe('tok');
  });

  it('login maps a server error to ApiError and stays signed out', async () => {
    const p = service.login({ email: 'a@b.co', password: 'x' });
    http.expectOne('/api/auth/login').flush(
      { error: { code: 'INVALID_CREDENTIALS', message: 'Email or password is incorrect.' } },
      { status: 401, statusText: 'x' },
    );
    const err = (await p.catch((e) => e)) as ApiError;
    expect(err).toBeInstanceOf(ApiError);
    expect(err.code).toBe('INVALID_CREDENTIALS');
    expect(err.message).toBe('Email or password is incorrect.');
    expect(service.isAuthenticated()).toBe(false);
  });

  it('register surfaces field errors', async () => {
    const p = service.register({ fullName: 'A', email: 'a@b.co', password: 'abcdefg1', confirmPassword: 'abcdefg1' });
    http.expectOne('/api/auth/register').flush(
      { error: { code: 'EMAIL_ALREADY_REGISTERED', message: 'm', fields: [{ field: 'email', message: 'This email is already registered.' }] } },
      { status: 409, statusText: 'x' },
    );
    const err = (await p.catch((e) => e)) as ApiError;
    expect(err.fields['email']).toBe('This email is already registered.');
  });

  it('restoreSession success signs the user in', async () => {
    const p = service.restoreSession();
    http.expectOne('/api/auth/refresh').flush(body);
    await p;
    expect(service.isAuthenticated()).toBe(true);
    expect(service.restoreUnavailable()).toBe(false);
  });

  it('restoreSession with no cookie (401) leaves the user signed out', async () => {
    const p = service.restoreSession();
    http.expectOne('/api/auth/refresh').flush({}, { status: 401, statusText: 'x' });
    await p;
    expect(service.isAuthenticated()).toBe(false);
    expect(service.restoreUnavailable()).toBe(false);
  });

  it('restoreSession when the server is down does not throw and is flagged', async () => {
    const p = service.restoreSession();
    http.expectOne('/api/auth/refresh').flush(null, { status: 503, statusText: 'x' });
    await p;
    expect(service.restoreUnavailable()).toBe(true);
  });

  it('logout clears state even if the server call fails, then goes to the landing page', async () => {
    store.set(body as never);
    const nav = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const p = service.logout();
    const req = http.expectOne('/api/auth/logout');
    expect(req.request.headers.get('Authorization')).toBe('Bearer tok');
    req.flush(null, { status: 500, statusText: 'x' });
    await p;
    expect(store.isAuthenticated()).toBe(false);
    expect(nav).toHaveBeenCalledWith('/');
  });
});
