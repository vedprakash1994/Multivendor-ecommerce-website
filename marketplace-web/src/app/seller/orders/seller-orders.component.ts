import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { IncomingOrder } from '../../orders/order.models';
import { OrderService } from '../../orders/order.service';

@Component({
  selector: 'app-seller-orders',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, RouterLink],
  templateUrl: './seller-orders.component.html',
  styleUrl: '../../orders/orders.scss'
})
export class SellerOrdersComponent implements OnInit {
  private readonly orderService = inject(OrderService);
  readonly orders = signal<IncomingOrder[] | undefined>(undefined);
  readonly busyId = signal<string | null>(null);
  readonly errorMessage = signal('');

  ngOnInit(): void { this.load(); }

  load(): void {
    this.orderService.listIncoming().subscribe({
      next: orders => this.orders.set(orders),
      error: error => { this.orders.set([]); this.errorMessage.set(error.error?.message ?? 'Could not load orders.'); }
    });
  }

  ship(order: IncomingOrder): void {
    this.errorMessage.set('');
    this.busyId.set(order.id);
    this.orderService.ship(order.id).pipe(finalize(() => this.busyId.set(null))).subscribe({
      next: () => this.load(),
      error: error => this.errorMessage.set(error.error?.message ?? 'Could not mark as shipped.')
    });
  }
}
