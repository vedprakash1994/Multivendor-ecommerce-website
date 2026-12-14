import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { OrderSummary } from '../order.models';
import { OrderService } from '../order.service';

@Component({
  selector: 'app-order-list',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, RouterLink],
  templateUrl: './order-list.component.html',
  styleUrl: '../orders.scss'
})
export class OrderListComponent {
  readonly orders = toSignal(inject(OrderService).listMine().pipe(catchError(() => of([] as OrderSummary[]))));
}
