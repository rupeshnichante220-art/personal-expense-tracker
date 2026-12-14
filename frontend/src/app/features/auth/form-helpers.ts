import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';
import { ApiError } from '../../core/http/api-error';

/** Wraps one of the plain rule functions as an Angular validator (error key `msg` holds the text). */
export const rule =
  (fn: (value: string) => string | null): ValidatorFn =>
  (c: AbstractControl): ValidationErrors | null => {
    const msg = fn(String(c.value ?? ''));
    return msg ? { msg } : null;
  };

/** The message to show for a control: a server error wins over client checks (AUTH-AC-22). */
export function messageFor(c: AbstractControl, serverFields: Record<string, string>, name: string, submitted: boolean): string | null {
  if (serverFields[name]) return serverFields[name];
  if (!(c.touched || submitted)) return null;
  return (c.errors?.['msg'] as string | undefined) ?? null;
}

const COOKIES_MESSAGE = 'Your browser is blocking cookies. Enable cookies for this site and try again.';

/** Banner text for an error that is not tied to one field. */
export function bannerFor(e: ApiError): string {
  if (e.code === 'FORBIDDEN') return COOKIES_MESSAGE;
  return e.message;
}
