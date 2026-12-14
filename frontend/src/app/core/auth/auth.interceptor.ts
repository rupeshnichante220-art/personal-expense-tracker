import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { RefreshCoordinator } from './refresh-coordinator';
import { SessionStore } from './session-store';

export const SESSION_ENDED_REASON = 'session-ended';

const isAuthEndpoint = (url: string) => url.startsWith('/api/auth/');
const isApi = (url: string) => url.startsWith('/api/');

/**
 * Adds the bearer token to API calls. On a 401 it asks the RefreshCoordinator for a new token and repeats
 * the request ONCE (so a form submit is not lost when the token expired meanwhile, EC-12). If the session
 * cannot be renewed it clears state and sends the user to the login page with a "session ended" notice
 * (FR-02.3). A temporary failure (network/5xx) never logs the user out (E-20).
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  // Register/login/refresh/logout carry no bearer and are never retried.
  if (!isApi(req.url) || isAuthEndpoint(req.url)) return next(req);

  const store = inject(SessionStore);
  const coordinator = inject(RefreshCoordinator);
  const router = inject(Router);

  const withToken = (r: HttpRequest<unknown>) => {
    const token = store.accessToken();
    return token ? r.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : r;
  };

  return next(withToken(req)).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) return throwError(() => error);

      return from(coordinator.refresh()).pipe(
        switchMap((result) => {
          if (result === 'ok') return next(withToken(req)); // the single repeat; a second 401 is returned as is
          if (result === 'ended') {
            store.clear();
            void router.navigate(['/login'], { queryParams: { reason: SESSION_ENDED_REASON } });
          }
          return throwError(() => error);
        }),
      );
    }),
  );
};
