import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessionStore } from './session-store';

/** Protected pages: an unauthenticated visitor is sent to the login page and sees no data (FR-02.3, AUTH-FR-31). */
export const authGuard: CanActivateFn = () => {
  const store = inject(SessionStore);
  return store.isAuthenticated() ? true : inject(Router).createUrlTree(['/login']);
};

/** Landing, login and register: a signed-in user goes to the dashboard instead (AUTH-FR-35). */
export const guestGuard: CanActivateFn = () => {
  const store = inject(SessionStore);
  return store.isAuthenticated() ? inject(Router).createUrlTree(['/dashboard']) : true;
};
