import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, Observable, of, throwError } from 'rxjs';
import { apiBaseUrl } from '../api.config';
import { SellerApplication, SellerApplicationRequest, SellerStatus } from './seller.models';

@Injectable({ providedIn: 'root' })
export class SellerService {
  private readonly http = inject(HttpClient);

  /** Customer: apply to open a shop, or resubmit after a rejection. */
  apply(request: SellerApplicationRequest): Observable<SellerApplication> {
    return this.http.post<SellerApplication>(`${apiBaseUrl}/sellers/applications`, request);
  }

  /** The signed-in user's application, or null when they have not applied (404). */
  getMine(): Observable<SellerApplication | null> {
    return this.http.get<SellerApplication>(`${apiBaseUrl}/sellers/applications/me`).pipe(
      catchError((error: HttpErrorResponse) => error.status === 404 ? of(null) : throwError(() => error)));
  }

  /** Admin: list applications, optionally by status. */
  list(status: SellerStatus | null): Observable<SellerApplication[]> {
    const query = status ? `?status=${status}` : '';
    return this.http.get<SellerApplication[]>(`${apiBaseUrl}/admin/seller-applications${query}`);
  }

  approve(id: string): Observable<SellerApplication> {
    return this.http.post<SellerApplication>(`${apiBaseUrl}/admin/seller-applications/${id}/approve`, {});
  }

  reject(id: string, reason: string): Observable<SellerApplication> {
    return this.http.post<SellerApplication>(`${apiBaseUrl}/admin/seller-applications/${id}/reject`, { reason });
  }
}
