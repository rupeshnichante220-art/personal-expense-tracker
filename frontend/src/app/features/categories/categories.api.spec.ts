import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { ApiError } from '../../core/http/api-error';
import { CategoriesApi } from './categories.api';

describe('CategoriesApi', () => {
  let api: CategoriesApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(CategoriesApi);
    http = TestBed.inject(HttpTestingController);
  });

  it('list unwraps items', async () => {
    const p = api.list();
    http.expectOne('/api/categories').flush({ items: [{ id: '1', name: 'Food' }] });
    expect((await p)[0].name).toBe('Food');
  });

  it('create posts only the name', async () => {
    const p = api.create('Gym');
    const req = http.expectOne('/api/categories');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ name: 'Gym' });
    req.flush({ id: '2', name: 'Gym' });
    await p;
  });

  it('rename puts to the id', async () => {
    const p = api.rename('abc', 'New');
    const req = http.expectOne('/api/categories/abc');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ name: 'New' });
    req.flush({});
    await p;
  });

  it('delete sends the replacement as a query parameter and omits it when null', async () => {
    const withReplacement = api.delete('a', 'b');
    const r1 = http.expectOne((r) => r.url === '/api/categories/a');
    expect(r1.request.method).toBe('DELETE');
    expect(r1.request.params.get('replacementCategoryId')).toBe('b');
    r1.flush({ deletedCategoryId: 'a', reassignedExpenseCount: 1, replacementCategoryId: 'b' });
    await withReplacement;

    const without = api.delete('a', null);
    const r2 = http.expectOne((r) => r.url === '/api/categories/a');
    expect(r2.request.params.has('replacementCategoryId')).toBe(false);
    r2.flush({ deletedCategoryId: 'a', reassignedExpenseCount: 0 });
    await without;
  });

  it('converts HTTP failures to ApiError with field errors', async () => {
    const p = api.create('x');
    http.expectOne('/api/categories').flush(
      { error: { code: 'CATEGORY_NAME_EXISTS', message: 'dup', fields: [{ field: 'name', message: 'dup' }] } },
      { status: 409, statusText: 'Conflict' },
    );
    const err = (await p.catch((e) => e)) as ApiError;
    expect(err).toBeInstanceOf(ApiError);
    expect(err.code).toBe('CATEGORY_NAME_EXISTS');
    expect(err.fields['name']).toBe('dup');
  });
});
