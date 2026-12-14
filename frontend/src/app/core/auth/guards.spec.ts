import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { describe, expect, it } from 'vitest';
import { authGuard, guestGuard } from './guards';
import { SessionStore } from './session-store';

const run = (guard: typeof authGuard) =>
  TestBed.runInInjectionContext(() => guard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot));

const signIn = () =>
  TestBed.inject(SessionStore).set({
    user: { id: '1', fullName: 'Ann', email: 'a@b.co' },
    accessToken: 't',
    tokenType: 'Bearer',
    expiresIn: 3600,
  });

describe('route guards', () => {
  const setup = () => TestBed.configureTestingModule({ providers: [provideRouter([])] });

  it('authGuard sends a guest to /login', () => {
    setup();
    const r = run(authGuard) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(r)).toBe('/login');
  });
  it('authGuard lets a signed-in user through', () => {
    setup();
    signIn();
    expect(run(authGuard)).toBe(true);
  });
  it('guestGuard lets a guest through', () => {
    setup();
    expect(run(guestGuard)).toBe(true);
  });
  it('guestGuard sends a signed-in user to /dashboard', () => {
    setup();
    signIn();
    expect(TestBed.inject(Router).serializeUrl(run(guestGuard) as UrlTree)).toBe('/dashboard');
  });
});
