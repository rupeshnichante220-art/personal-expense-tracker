import { Injectable, computed, signal } from '@angular/core';
import { AuthResponse, UserDto } from './auth.models';

/**
 * The signed-in state. The access token lives ONLY in this object's memory: never in localStorage,
 * sessionStorage or a cookie (AUTH-FR-19, T-TOK-24). A page reload therefore starts signed out and
 * the app restores the session by calling refresh (AUTH-FR-24).
 */
@Injectable({ providedIn: 'root' })
export class SessionStore {
  private readonly _user = signal<UserDto | null>(null);
  private readonly _accessToken = signal<string | null>(null);

  readonly user = this._user.asReadonly();
  readonly accessToken = this._accessToken.asReadonly();
  readonly isAuthenticated = computed(() => this._user() !== null);

  set(response: AuthResponse): void {
    this._user.set(response.user);
    this._accessToken.set(response.accessToken);
  }

  clear(): void {
    this._user.set(null);
    this._accessToken.set(null);
  }
}
