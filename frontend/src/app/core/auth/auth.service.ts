import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { toApiError } from '../http/api-error';
import { AuthResponse, LoginRequest, RegisterRequest } from './auth.models';
import { RefreshCoordinator } from './refresh-coordinator';
import { SessionStore } from './session-store';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly store = inject(SessionStore);
  private readonly coordinator = inject(RefreshCoordinator);
  private readonly router = inject(Router);

  readonly user = this.store.user;
  readonly isAuthenticated = this.store.isAuthenticated;
  /** True when the first session restore could not reach the server (not the same as "signed out"). */
  readonly restoreUnavailable = signal(false);

  /** Registers and signs in (the server logs the user in automatically, FR-01.6). Throws ApiError. */
  async register(request: RegisterRequest): Promise<void> {
    await this.startSession('/api/auth/register', request);
  }

  /** Throws ApiError. A wrong email or password is INVALID_CREDENTIALS (one generic message). */
  async login(request: LoginRequest): Promise<void> {
    await this.startSession('/api/auth/login', request);
  }

  /**
   * Runs before the first render: the access token is only in memory, so a reload restores the session through
   * the refresh cookie (AUTH-FR-24). The index page shows a loading state meanwhile, never the login page.
   */
  async restoreSession(): Promise<void> {
    const result = await this.coordinator.refresh();
    this.restoreUnavailable.set(result === 'unavailable');
  }

  /**
   * Ends the session. The local state is always cleared, even if the server call fails: the user asked to sign out,
   * and the in-memory token is gone either way. Then the home screen (landing page) is shown (Q-04).
   */
  async logout(): Promise<void> {
    const token = this.store.accessToken();
    this.coordinator.cancel();
    try {
      await firstValueFrom(
        this.http.post<void>('/api/auth/logout', null, token ? { headers: { Authorization: `Bearer ${token}` } } : {}),
      );
    } catch {
      // Intent is satisfied locally; the server session also expires on its own.
    } finally {
      this.store.clear();
    }
    await this.router.navigateByUrl('/');
  }

  private async startSession(url: string, body: unknown): Promise<void> {
    try {
      const response = await firstValueFrom(this.http.post<AuthResponse>(url, body));
      this.store.set(response);
      this.coordinator.scheduleFor(response.expiresIn);
      this.restoreUnavailable.set(false);
    } catch (e) {
      throw toApiError(e);
    }
  }
}
