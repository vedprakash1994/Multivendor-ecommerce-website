import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import { apiBaseUrl } from '../api.config';

export interface Category { id: string; name: string; slug: string; productCount: number; }

@Injectable({ providedIn: 'root' })
export class CategoryService {
  private readonly http = inject(HttpClient);
  /** Categories rarely change, so one request is shared by every subscriber. */
  private readonly categories$ = this.http.get<Category[]>(`${apiBaseUrl}/categories`).pipe(shareReplay({ bufferSize: 1, refCount: false }));

  list(): Observable<Category[]> { return this.categories$; }
}
