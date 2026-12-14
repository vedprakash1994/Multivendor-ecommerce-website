import { CurrencyPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { catchError, debounceTime, finalize, map, of, startWith, switchMap } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { CartService } from '../cart/cart.service';
import { CategoryService } from '../catalog/category.service';
import { AiSearchResult, CatalogQuery, CatalogSort, PagedResult, Product } from '../product.model';
import { ProductService } from '../product.service';

type CatalogState =
  | { status: 'loading' }
  | { status: 'ready'; result: PagedResult<Product> }
  | { status: 'error'; message: string };

const sorts: CatalogSort[] = ['name', 'price_asc', 'price_desc', 'newest'];
const pricePattern = /^\d+(\.\d{1,2})?$/;

/** Reads the catalog query from the URL, ignoring anything malformed. */
function toQuery(params: ParamMap): CatalogQuery {
  const price = (key: string) => { const value = params.get(key); return value && pricePattern.test(value) ? Number(value) : undefined; };
  const sort = params.get('sort') as CatalogSort | null;
  const page = Number(params.get('page'));
  return {
    search: params.get('search')?.slice(0, 100) || undefined,
    categoryId: params.get('categoryId') || undefined,
    minPrice: price('minPrice'),
    maxPrice: price('maxPrice'),
    inStock: params.get('inStock') === 'true',
    sort: sort && sorts.includes(sort) ? sort : 'name',
    page: Number.isInteger(page) && page > 1 ? page : 1,
    pageSize: 12
  };
}

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [CurrencyPipe, ReactiveFormsModule, RouterLink],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss'
})
export class HomeComponent {
  private readonly productService = inject(ProductService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  readonly auth = inject(AuthService);
  readonly cart = inject(CartService);
  /** Short feedback under a card after "Add to cart": product id + message. */
  readonly cartMessage = signal<{ productId: string; text: string; error: boolean } | null>(null);
  readonly addingId = signal<string | null>(null);

  readonly sortOptions: { value: CatalogSort; label: string }[] = [
    { value: 'name', label: 'Name A–Z' },
    { value: 'price_asc', label: 'Price: low to high' },
    { value: 'price_desc', label: 'Price: high to low' },
    { value: 'newest', label: 'Newest' }
  ];
  readonly categories = toSignal(inject(CategoryService).list().pipe(catchError(() => of([]))), { initialValue: [] });

  readonly filters = inject(FormBuilder).nonNullable.group({
    search: [''],
    categoryId: [''],
    sort: ['name' as CatalogSort],
    inStock: [false],
    minPrice: [''],
    maxPrice: ['']
  });

  /** The URL is the single source of truth: filters are shareable and Back works. */
  private readonly query$ = this.route.queryParamMap.pipe(map(toQuery));

  readonly state = toSignal(
    this.query$.pipe(switchMap(query => this.productService.search(query).pipe(
      map((result): CatalogState => ({ status: 'ready', result })),
      catchError(error => of<CatalogState>({ status: 'error', message: error.error?.title ?? 'The catalog could not be loaded.' })),
      startWith<CatalogState>({ status: 'loading' })))),
    { initialValue: { status: 'loading' } as CatalogState });

  constructor() {
    if (this.auth.isAuthenticated()) this.cart.load().subscribe({ error: () => undefined });
    // URL -> form (first load and browser Back/Forward), without triggering a new navigation.
    this.query$.pipe(takeUntilDestroyed()).subscribe(query => this.filters.setValue({
      search: query.search ?? '',
      categoryId: query.categoryId ?? '',
      sort: query.sort ?? 'name',
      inStock: query.inStock ?? false,
      minPrice: query.minPrice?.toString() ?? '',
      maxPrice: query.maxPrice?.toString() ?? ''
    }, { emitEvent: false }));

    // Form -> URL. Typing waits 300 ms; any filter change starts again at page 1.
    this.filters.valueChanges.pipe(debounceTime(300), takeUntilDestroyed()).subscribe(() => this.navigate(1));
  }

  addToCart(product: Product): void {
    if (!this.auth.isAuthenticated()) {
      void this.router.navigate(['/sign-in'], { queryParams: { returnUrl: this.router.url } });
      return;
    }
    this.addingId.set(product.id);
    this.cart.add(product.id).subscribe({
      next: () => { this.addingId.set(null); this.cartMessage.set({ productId: product.id, text: 'Added to your cart.', error: false }); },
      error: error => {
        this.addingId.set(null);
        this.cartMessage.set({ productId: product.id, text: error.error?.message ?? 'Could not add to cart.', error: true });
      }
    });
  }

  // "Ask in your own words": the AI only fills in the normal filters, which the shopper can then adjust.
  readonly askControl = new FormControl('', { nonNullable: true, validators: [Validators.minLength(2), Validators.maxLength(200)] });
  readonly asking = signal(false);
  readonly askResult = signal<AiSearchResult | null>(null);
  readonly askError = signal('');

  ask(): void {
    const query = this.askControl.value.trim();
    if (query.length < 2 || this.askControl.invalid) return;
    this.askError.set('');
    this.asking.set(true);
    this.productService.aiSearch(query).pipe(finalize(() => this.asking.set(false))).subscribe({
      next: result => {
        this.askResult.set(result);
        const found = result.interpretation;
        this.filters.setValue({
          search: found.keywords ?? '',
          categoryId: found.categoryId ?? '',
          sort: found.sort,
          inStock: found.inStockOnly,
          minPrice: found.minPrice?.toString() ?? '',
          maxPrice: found.maxPrice?.toString() ?? ''
        }, { emitEvent: false });
        this.navigate(1);
      },
      error: error => this.askError.set(error.status === 429
        ? 'Too many questions in a minute. Please wait a moment.'
        : 'The search assistant could not answer. Try the filters below.')
    });
  }

  clearAsk(): void { this.askResult.set(null); this.askControl.reset(''); }

  /** Human-readable summary of what the assistant understood, e.g. "Coffee & Tea · under 2000". */
  describe(result: AiSearchResult): string {
    const found = result.interpretation;
    const parts: string[] = [];
    if (found.keywords) parts.push(`"${found.keywords}"`);
    if (found.categoryName) parts.push(found.categoryName);
    if (found.minPrice !== null && found.maxPrice !== null) parts.push(`${found.minPrice} to ${found.maxPrice}`);
    else if (found.maxPrice !== null) parts.push(`under ${found.maxPrice}`);
    else if (found.minPrice !== null) parts.push(`from ${found.minPrice}`);
    if (found.inStockOnly) parts.push('in stock');
    if (found.sort === 'price_asc') parts.push('cheapest first');
    if (found.sort === 'price_desc') parts.push('most expensive first');
    if (found.sort === 'newest') parts.push('newest first');
    return parts.length ? parts.join(' · ') : 'everything';
  }

  goToPage(page: number): void {
    this.navigate(page);
    document.getElementById('catalog')?.scrollIntoView({ behavior: 'smooth' });
  }

  clearFilters(): void {
    this.filters.reset({ search: '', categoryId: '', sort: 'name', inStock: false, minPrice: '', maxPrice: '' });
  }

  hasFilters(): boolean {
    const value = this.filters.getRawValue();
    return !!(value.search || value.categoryId || value.inStock || value.minPrice || value.maxPrice);
  }

  private navigate(page: number): void {
    const value = this.filters.getRawValue();
    const price = (text: string) => pricePattern.test(text.trim()) ? text.trim() : null;
    void this.router.navigate([], {
      relativeTo: this.route,
      replaceUrl: true,
      queryParams: {
        search: value.search.trim() || null,
        categoryId: value.categoryId || null,
        sort: value.sort !== 'name' ? value.sort : null,
        inStock: value.inStock ? 'true' : null,
        minPrice: price(value.minPrice),
        maxPrice: price(value.maxPrice),
        page: page > 1 ? page : null
      }
    });
  }
}
