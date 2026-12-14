import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { catchError, combineLatest, debounceTime, distinctUntilChanged, map, of, startWith } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { ProductService } from '../product.service';
import { Product } from '../product.model';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [CurrencyPipe, ReactiveFormsModule, RouterLink],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss'
})
export class HomeComponent {
  private readonly productService = inject(ProductService);
  readonly auth = inject(AuthService);
  readonly search = new FormControl('', { nonNullable: true });
  readonly products = toSignal(
    combineLatest([
      this.productService.getProducts().pipe(catchError((_error: HttpErrorResponse) => of([] as Product[]))),
      this.search.valueChanges.pipe(startWith(''), debounceTime(250), distinctUntilChanged())
    ]).pipe(map(([products, query]) => {
      const normalizedQuery = query.trim().toLocaleLowerCase();
      return normalizedQuery ? products.filter(product => `${product.name} ${product.shopName}`.toLocaleLowerCase().includes(normalizedQuery)) : products;
    })),
    { initialValue: [] as Product[] }
  );
}
