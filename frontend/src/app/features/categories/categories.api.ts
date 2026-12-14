import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { toApiError } from '../../core/http/api-error';
import { Category, CategoryList, DeleteCategoryResult } from './category.models';

/** Thin HTTP layer. Every failure is converted to an ApiError so pages deal with one error type. */
@Injectable({ providedIn: 'root' })
export class CategoriesApi {
  private readonly http = inject(HttpClient);

  async list(): Promise<Category[]> {
    return (await this.call(this.http.get<CategoryList>('/api/categories'))).items;
  }

  create(name: string): Promise<Category> {
    return this.call(this.http.post<Category>('/api/categories', { name }));
  }

  rename(id: string, name: string): Promise<Category> {
    return this.call(this.http.put<Category>(`/api/categories/${encodeURIComponent(id)}`, { name }));
  }

  delete(id: string, replacementCategoryId: string | null): Promise<DeleteCategoryResult> {
    let params = new HttpParams();
    if (replacementCategoryId) params = params.set('replacementCategoryId', replacementCategoryId);
    return this.call(this.http.delete<DeleteCategoryResult>(`/api/categories/${encodeURIComponent(id)}`, { params }));
  }

  private async call<T>(request: import('rxjs').Observable<T>): Promise<T> {
    try {
      return await firstValueFrom(request);
    } catch (e) {
      throw toApiError(e);
    }
  }
}
