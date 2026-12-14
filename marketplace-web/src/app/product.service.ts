import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { apiBaseUrl } from './api.config';
import { CatalogQuery, PagedResult, Product } from './product.model';

@Injectable({ providedIn: 'root' })
export class ProductService {
  private readonly http = inject(HttpClient);

  /** Server-side search: only the requested page travels over the network. */
  search(query: CatalogQuery): Observable<PagedResult<Product>> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== null && value !== '' && value !== false) params = params.set(key, String(value));
    }
    return this.http.get<PagedResult<Product>>(`${apiBaseUrl}/products`, { params });
  }
}
