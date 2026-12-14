import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { apiBaseUrl } from '../api.config';
import { Order } from '../orders/order.models';
import { Cart } from './cart.models';

/**
 * The cart lives on the server (so it survives sign-out and other devices).
 * This service keeps the latest copy in a signal so the header badge updates everywhere.
 */
@Injectable({ providedIn: 'root' })
export class CartService {
  private readonly http = inject(HttpClient);
  private readonly cartState = signal<Cart | null>(null);

  readonly cart = this.cartState.asReadonly();
  readonly itemCount = computed(() => this.cartState()?.itemCount ?? 0);

  load(): Observable<Cart> {
    return this.http.get<Cart>(`${apiBaseUrl}/cart`).pipe(tap(cart => this.cartState.set(cart)));
  }

  setQuantity(productId: string, quantity: number): Observable<Cart> {
    return this.http.put<Cart>(`${apiBaseUrl}/cart/items/${productId}`, { quantity }).pipe(tap(cart => this.cartState.set(cart)));
  }

  /** Adds one more of a product (or the first one). */
  add(productId: string): Observable<Cart> {
    const current = this.cartState()?.lines.find(line => line.productId === productId)?.quantity ?? 0;
    return this.setQuantity(productId, current + 1);
  }

  remove(productId: string): Observable<Cart> {
    return this.http.delete<Cart>(`${apiBaseUrl}/cart/items/${productId}`).pipe(tap(cart => this.cartState.set(cart)));
  }

  /** Checkout sends no items or prices: the server uses its own cart and current prices. */
  checkout(): Observable<Order> {
    return this.http.post<Order>(`${apiBaseUrl}/orders`, {}).pipe(tap(() => this.cartState.set({ lines: [], itemCount: 0, total: 0, canCheckout: false })));
  }

  clear(): void { this.cartState.set(null); }
}
