import { HttpErrorResponse } from '@angular/common/http';

export const NETWORK_MESSAGE = 'We could not reach the server. Check your connection and try again.';
export const GENERIC_MESSAGE = 'Something went wrong. Please try again.';

/** A failed API call in a form the UI can use: field errors go next to inputs, `message` goes in a banner. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly code: string,
    message: string,
    readonly fields: Record<string, string> = {},
    readonly retryAfterSeconds: number | null = null,
    readonly traceId: string | null = null,
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

interface ErrorBody {
  error?: {
    code?: string;
    message?: string;
    traceId?: string;
    fields?: { field: string; message: string }[];
  };
}

export function waitText(seconds: number): string {
  if (seconds < 60) return `${seconds} second${seconds === 1 ? '' : 's'}`;
  const minutes = Math.ceil(seconds / 60);
  return `${minutes} minute${minutes === 1 ? '' : 's'}`;
}

/** Converts anything thrown by HttpClient into an ApiError. Never swallows: unknown errors become a generic one. */
export function toApiError(e: unknown): ApiError {
  if (e instanceof ApiError) return e;
  if (!(e instanceof HttpErrorResponse)) return new ApiError(-1, 'UNKNOWN', GENERIC_MESSAGE);

  if (e.status === 0) return new ApiError(0, 'NETWORK', NETWORK_MESSAGE);

  const body = (e.error ?? {}) as ErrorBody;
  const err = body.error;
  const fields = Object.fromEntries((err?.fields ?? []).map((f) => [f.field, f.message]));
  const retryHeader = Number(e.headers?.get('Retry-After'));
  const retryAfter = Number.isFinite(retryHeader) && retryHeader > 0 ? retryHeader : null;

  let message: string;
  if (e.status >= 500) message = GENERIC_MESSAGE; // never show server internals
  else if (e.status === 429)
    message = retryAfter ? `Too many attempts. Try again in ${waitText(retryAfter)}.` : 'Too many attempts. Try again later.';
  else message = err?.message ?? GENERIC_MESSAGE;

  return new ApiError(e.status, err?.code ?? 'UNKNOWN', message, fields, retryAfter, err?.traceId ?? null);
}
