import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { apiBaseUrl } from '../api.config';
import { IncomingOrder, Order, OrderSummary } from './order.models';

@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly http = inject(HttpClient);

  listMine(): Observable<OrderSummary[]> { return this.http.get<OrderSummary[]>(`${apiBaseUrl}/orders`); }
  get(id: string): Observable<Order> { return this.http.get<Order>(`${apiBaseUrl}/orders/${id}`); }
  listIncoming(): Observable<IncomingOrder[]> { return this.http.get<IncomingOrder[]>(`${apiBaseUrl}/seller/orders`); }
  ship(sellerOrderId: string): Observable<{ status: string }> { return this.http.post<{ status: string }>(`${apiBaseUrl}/seller/orders/${sellerOrderId}/ship`, {}); }
}
