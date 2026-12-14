import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthResponse } from './auth.models';
import { SessionStore } from './session-store';

/**
 * ok          a new access token is stored
 * ended       the session is over (401): the user must log in again
 * unavailable temporary problem (network, 5xx, repeated race): the session is NOT ended (E-20)
 */
export type RefreshResult = 'ok' | 'ended' | 'unavailable';

export const REFRESH_URL = '/api/auth/refresh';
/** Renew this long before the access token expires, so users rarely see a 401 at all. */
export const REFRESH_LEAD_SECONDS = 120;
export const RACE_RETRY_MS = 250;
const UNAVAILABLE_RETRY_MS = 30_000;

/**
 * Exactly one refresh call at a time, shared by everything that needs one (EC-13), plus a timer that
 * renews shortly before expiry (AUTH-FR-23). A benign 409 (another tab rotated the cookie first) is
 * retried once, because by then the browser holds the new cookie (EC-14).
 */
@Injectable({ providedIn: 'root' })
export class RefreshCoordinator {
  private readonly http = inject(HttpClient);
  private readonly store = inject(SessionStore);
  private inflight: Promise<RefreshResult> | null = null;
  private timer: ReturnType<typeof setTimeout> | null = null;

  refresh(): Promise<RefreshResult> {
    this.inflight ??= this.run().finally(() => (this.inflight = null));
    return this.inflight;
  }

  /** Call after login/register. Refresh success reschedules itself. */
  scheduleFor(expiresInSeconds: number): void {
    this.cancel();
    const ms = Math.max((expiresInSeconds - REFRESH_LEAD_SECONDS) * 1000, 5000);
    this.timer = setTimeout(() => void this.refreshFromTimer(), ms);
  }

  cancel(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
  }

  private async refreshFromTimer(): Promise<void> {
    this.timer = null;
    if (!this.store.isAuthenticated()) return;
    const result = await this.refresh();
    // A temporary failure must not log the user out: try again later while still signed in.
    if (result === 'unavailable' && this.store.isAuthenticated()) {
      this.timer = setTimeout(() => void this.refreshFromTimer(), UNAVAILABLE_RETRY_MS);
    }
  }

  private async run(): Promise<RefreshResult> {
    for (let attempt = 0; attempt < 2; attempt++) {
      try {
        const response = await firstValueFrom(this.http.post<AuthResponse>(REFRESH_URL, null));
        this.store.set(response);
        this.scheduleFor(response.expiresIn);
        return 'ok';
      } catch (e) {
        const error = e as HttpErrorResponse;
        if (error.status === 401) {
          this.store.clear();
          this.cancel();
          return 'ended';
        }
        const benignRace = error.status === 409 && error.error?.error?.code === 'REFRESH_IN_PROGRESS';
        if (benignRace && attempt === 0) {
          await new Promise((resolve) => setTimeout(resolve, RACE_RETRY_MS));
          continue;
        }
        return 'unavailable';
      }
    }
    return 'unavailable';
  }
}
