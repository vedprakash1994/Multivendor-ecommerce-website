import { CurrencyPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { CartLine, MaxCartQuantity } from './cart.models';
import { CartService } from './cart.service';

@Component({
  selector: 'app-cart',
  standalone: true,
  imports: [CurrencyPipe, RouterLink],
  templateUrl: './cart.component.html',
  styleUrl: './cart.component.scss'
})
export class CartComponent implements OnInit {
  readonly cartService = inject(CartService);
  private readonly router = inject(Router);
  readonly max = MaxCartQuantity;
  readonly busy = signal(false);
  readonly placing = signal(false);
  readonly errorMessage = signal('');

  /** Lines grouped by shop, because each shop ships its own part. */
  readonly shops = computed(() => {
    const groups = new Map<string, { shopName: string; lines: CartLine[]; subtotal: number }>();
    for (const line of this.cartService.cart()?.lines ?? []) {
      const group = groups.get(line.sellerId) ?? { shopName: line.shopName, lines: [], subtotal: 0 };
      group.lines.push(line);
      group.subtotal += line.lineTotal;
      groups.set(line.sellerId, group);
    }
    return [...groups.values()];
  });

  ngOnInit(): void { this.cartService.load().subscribe({ error: () => this.errorMessage.set('Could not load your cart.') }); }

  change(line: CartLine, quantity: number): void {
    if (quantity < 1) { this.remove(line); return; }
    this.run(this.cartService.setQuantity(line.productId, Math.min(quantity, this.max)));
  }

  remove(line: CartLine): void { this.run(this.cartService.remove(line.productId)); }

  placeOrder(): void {
    this.errorMessage.set('');
    this.placing.set(true);
    this.cartService.checkout().pipe(finalize(() => this.placing.set(false))).subscribe({
      next: order => void this.router.navigate(['/orders', order.id], { queryParams: { placed: 1 } }),
      error: error => {
        this.errorMessage.set(error.error?.message ?? 'Your order could not be placed.');
        this.cartService.load().subscribe(); // show the latest stock and prices
      }
    });
  }

  private run(action: ReturnType<CartService['load']>): void {
    this.errorMessage.set('');
    this.busy.set(true);
    action.pipe(finalize(() => this.busy.set(false))).subscribe({
      error: error => this.errorMessage.set(error.error?.message ?? 'Could not update your cart.')
    });
  }
}
