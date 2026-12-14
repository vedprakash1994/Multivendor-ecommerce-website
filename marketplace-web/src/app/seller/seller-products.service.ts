import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { apiBaseUrl } from '../api.config';
import { SellerProduct, SellerProductRequest } from './seller-product.models';

/** The signed-in seller's own products. The API decides which shop that is from the JWT. */
@Injectable({ providedIn: 'root' })
export class SellerProductsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${apiBaseUrl}/seller/products`;

  list(): Observable<SellerProduct[]> { return this.http.get<SellerProduct[]>(this.url); }
  create(request: SellerProductRequest): Observable<SellerProduct> { return this.http.post<SellerProduct>(this.url, request); }
  update(id: string, request: SellerProductRequest): Observable<SellerProduct> { return this.http.put<SellerProduct>(`${this.url}/${id}`, request); }
  setActive(id: string, active: boolean): Observable<SellerProduct> {
    return this.http.post<SellerProduct>(`${this.url}/${id}/${active ? 'activate' : 'deactivate'}`, {});
  }
}
