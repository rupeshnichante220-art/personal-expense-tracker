/**
 * Client-side copies of the server validation rules (authentication.md section 6.1) for fast feedback.
 * The server is the authority: it re-validates everything and its field errors always win (AUTH-AC-22).
 * Each rule returns an error message, or null when the value is valid.
 */
export const MAX_NAME = 100;
export const MAX_EMAIL = 254;
export const MIN_PASSWORD = 8;
export const MAX_PASSWORD = 128;

const charCount = (s: string) => Array.from(s).length; // code points, like the server
const hasControl = (s: string) => /[\p{Cc}\u2028\u2029]/u.test(s);
const EMAIL = /^[^\s@]+@[^\s@.]+(\.[^\s@.]+)*\.[^\s@.]{2,}$/;

export function validateFullName(value: string): string | null {
  const v = value.trim();
  if (!v) return 'Full name is required.';
  if (charCount(v) > MAX_NAME) return 'Full name must be at most 100 characters.';
  if (hasControl(v)) return 'Full name contains invalid characters.';
  return null;
}

export function validateEmail(value: string): string | null {
  const v = value.trim();
  if (!v) return 'Email is required.';
  if (charCount(v) > MAX_EMAIL) return 'Email must be at most 254 characters.';
  const at = v.indexOf('@');
  if (!(at > 0 && at <= 64) || hasControl(v) || !EMAIL.test(v)) return 'Enter a valid email address.';
  return null;
}

/** Spaces and symbols are allowed and nothing is trimmed: a password is used exactly as typed. */
export function validatePassword(value: string): string | null {
  if (!value) return 'Password is required.';
  const n = charCount(value);
  if (n < MIN_PASSWORD) return 'Password must be at least 8 characters.';
  if (n > MAX_PASSWORD) return 'Password must be at most 128 characters.';
  if (!/\p{L}/u.test(value)) return 'Password must include at least one letter.';
  if (!/[0-9]/.test(value)) return 'Password must include at least one number.';
  return null;
}

export function validateConfirmPassword(value: string, password: string): string | null {
  if (!value) return 'Confirm password is required.';
  if (value !== password) return 'Passwords do not match.';
  return null;
}
