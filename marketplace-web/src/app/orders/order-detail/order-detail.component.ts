import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, map, of, switchMap } from 'rxjs';
import { Order } from '../order.models';
import { OrderService } from '../order.service';

@Component({
  selector: 'app-order-detail',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, RouterLink],
  templateUrl: './order-detail.component.html',
  styleUrl: '../orders.scss'
})
export class OrderDetailComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly orderService = inject(OrderService);
  readonly justPlaced = toSignal(this.route.queryParamMap.pipe(map(params => params.get('placed') === '1')), { initialValue: false });
  /** undefined = loading, null = not found (including someone else's order). */
  readonly order = toSignal(this.route.paramMap.pipe(
    switchMap(params => this.orderService.get(params.get('id') ?? '').pipe(catchError(() => of(null as Order | null))))));
}
