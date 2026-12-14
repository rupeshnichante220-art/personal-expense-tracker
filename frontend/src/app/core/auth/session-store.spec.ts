import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { AuthResponse } from './auth.models';
import { SessionStore } from './session-store';

const response: AuthResponse = {
  user: { id: '1', fullName: 'Ann', email: 'a@b.co' },
  accessToken: 'secret-token',
  tokenType: 'Bearer',
  expiresIn: 3600,
};

describe('SessionStore', () => {
  it('holds the token in memory only: nothing goes to web storage or cookies', () => {
    localStorage.clear();
    sessionStorage.clear();
    const store = TestBed.inject(SessionStore);
    store.set(response);
    expect(store.accessToken()).toBe('secret-token');
    expect(store.isAuthenticated()).toBe(true);
    expect(localStorage.length).toBe(0);
    expect(sessionStorage.length).toBe(0);
    expect(document.cookie).not.toContain('secret-token');
  });

  it('clear() signs out', () => {
    const store = TestBed.inject(SessionStore);
    store.set(response);
    store.clear();
    expect(store.accessToken()).toBeNull();
    expect(store.isAuthenticated()).toBe(false);
  });
});
