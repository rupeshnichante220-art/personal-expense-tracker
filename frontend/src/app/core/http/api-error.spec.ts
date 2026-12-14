import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { ApiError, GENERIC_MESSAGE, NETWORK_MESSAGE, toApiError } from './api-error';

const http = (status: number, error: unknown, headers?: Record<string, string>) =>
  new HttpErrorResponse({ status, error, headers: new HttpHeaders(headers) });

describe('toApiError', () => {
  it('maps the standard body with field errors', () => {
    const e = toApiError(http(400, { error: { code: 'VALIDATION_ERROR', message: 'Check the form.', traceId: 't1', fields: [{ field: 'email', message: 'Bad.' }] } }));
    expect(e.code).toBe('VALIDATION_ERROR');
    expect(e.fields).toEqual({ email: 'Bad.' });
    expect(e.traceId).toBe('t1');
  });
  it('status 0 is a network error', () => expect(toApiError(http(0, null)).message).toBe(NETWORK_MESSAGE));
  it('5xx never shows server text', () =>
    expect(toApiError(http(500, { error: { code: 'INTERNAL_ERROR', message: 'stack trace…' } })).message).toBe(GENERIC_MESSAGE));
  it('429 uses Retry-After', () => {
    const e = toApiError(http(429, { error: { code: 'RATE_LIMITED' } }, { 'Retry-After': '120' }));
    expect(e.message).toBe('Too many attempts. Try again in 2 minutes.');
    expect(e.retryAfterSeconds).toBe(120);
  });
  it('429 without header uses the default text', () =>
    expect(toApiError(http(429, { error: { code: 'RATE_LIMITED' } })).message).toBe('Too many attempts. Try again later.'));
  it('a non-JSON body still yields an ApiError', () => expect(toApiError(http(400, '<html>')).message).toBe(GENERIC_MESSAGE));
  it('unknown values become generic and ApiError passes through', () => {
    expect(toApiError(new Error('x')).message).toBe(GENERIC_MESSAGE);
    const a = new ApiError(400, 'X', 'm');
    expect(toApiError(a)).toBe(a);
  });
});
