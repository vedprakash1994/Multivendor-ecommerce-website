import { CurrencyPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { catchError, finalize, of } from 'rxjs';
import { AuthService } from '../../auth/auth.service';
import { CategoryService } from '../../catalog/category.service';
import { AiTone, ProductLimits, SellerProduct } from '../seller-product.models';
import { SellerProductsService } from '../seller-products.service';

/** Two decimal places at most, e.g. 18, 18.5, 18.50. */
const pricePattern = /^\d+(\.\d{1,2})?$/;

@Component({
  selector: 'app-seller-products',
  standalone: true,
  imports: [CurrencyPipe, ReactiveFormsModule, RouterLink],
  templateUrl: './seller-products.component.html',
  styleUrl: './seller-products.component.scss'
})
export class SellerProductsComponent implements OnInit {
  private readonly service = inject(SellerProductsService);
  private readonly formBuilder = inject(FormBuilder);
  readonly auth = inject(AuthService);
  readonly limits = ProductLimits;
  readonly categories = toSignal(inject(CategoryService).list().pipe(catchError(() => of([]))), { initialValue: [] });

  readonly products = signal<SellerProduct[] | undefined>(undefined);
  /** null = form closed, 'new' = adding, otherwise the id being edited. */
  readonly editing = signal<string | null>(null);
  readonly saving = signal(false);
  readonly busyId = signal<string | null>(null);
  readonly errorMessage = signal('');
  categoryName(id: string): string { return this.categories().find(category => category.id === id)?.name ?? ''; }

  // AI writer: notes and tone for the prompt; the result only fills the description field.
  readonly aiNotes = new FormControl('', { nonNullable: true, validators: [Validators.maxLength(500)] });
  readonly aiTone = new FormControl<AiTone>('warm', { nonNullable: true });
  readonly aiBusy = signal(false);
  readonly aiMessage = signal('');
  readonly aiHighlights = signal<string[]>([]);

  canSuggest(): boolean {
    return this.form.controls.name.valid && this.form.controls.categoryId.valid && this.aiNotes.valid && !this.aiBusy();
  }

  suggestDescription(): void {
    this.aiMessage.set('');
    this.aiHighlights.set([]);
    this.aiBusy.set(true);
    this.service.suggestDescription({
      productName: this.form.controls.name.value.trim(),
      categoryId: this.form.controls.categoryId.value,
      notes: this.aiNotes.value.trim(),
      tone: this.aiTone.value
    }).pipe(finalize(() => this.aiBusy.set(false))).subscribe({
      next: suggestion => {
        this.form.controls.description.setValue(suggestion.description);
        this.form.controls.description.markAsDirty();
        this.aiHighlights.set(suggestion.highlights);
        this.aiMessage.set('AI draft added below. Check every fact before saving: AI can make mistakes.');
      },
      error: error => this.aiMessage.set(error.status === 429
        ? 'Too many AI requests. Please wait a minute.'
        : error.error?.message ?? 'The AI writer is not available right now.')
    });
  }

  readonly activeCount = computed(() => this.products()?.filter(product => product.isActive).length ?? 0);

  readonly form = this.formBuilder.nonNullable.group({
    categoryId: ['', [Validators.required]],
    name: ['', [Validators.required, Validators.minLength(ProductLimits.nameMin), Validators.maxLength(ProductLimits.nameMax)]],
    description: ['', [Validators.maxLength(ProductLimits.descriptionMax)]],
    price: ['', [Validators.required, Validators.pattern(pricePattern), Validators.min(ProductLimits.priceMin), Validators.max(ProductLimits.priceMax)]],
    stockQuantity: ['0', [Validators.required, Validators.pattern(/^\d+$/), Validators.max(ProductLimits.stockMax)]]
  });

  ngOnInit(): void { this.load(); }

  load(): void {
    this.service.list().subscribe({
      next: products => this.products.set(products),
      error: error => { this.products.set([]); this.errorMessage.set(error.error?.message ?? 'Could not load your products.'); }
    });
  }

  startAdd(): void {
    this.errorMessage.set('');
    this.resetAi();
    this.form.reset({ categoryId: '', name: '', description: '', price: '', stockQuantity: '0' });
    this.editing.set('new');
  }

  startEdit(product: SellerProduct): void {
    this.errorMessage.set('');
    this.resetAi();
    this.form.reset({ categoryId: product.categoryId, name: product.name, description: product.description, price: product.price.toFixed(2), stockQuantity: String(product.stockQuantity) });
    this.editing.set(product.id);
  }

  cancel(): void { this.editing.set(null); }

  private resetAi(): void { this.aiNotes.reset(''); this.aiTone.reset('warm'); this.aiMessage.set(''); this.aiHighlights.set([]); }

  save(): void {
    this.errorMessage.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    const value = this.form.getRawValue();
    const request = { categoryId: value.categoryId, name: value.name.trim(), description: value.description.trim(), price: Number(value.price), stockQuantity: Number(value.stockQuantity) };
    const id = this.editing();
    const call = id === 'new' || id === null ? this.service.create(request) : this.service.update(id, request);

    this.saving.set(true);
    call.pipe(finalize(() => this.saving.set(false))).subscribe({
      next: () => { this.editing.set(null); this.load(); },
      error: error => this.errorMessage.set(error.error?.message ?? this.firstValidationError(error) ?? 'Could not save the product.')
    });
  }

  toggleActive(product: SellerProduct): void {
    this.errorMessage.set('');
    this.busyId.set(product.id);
    this.service.setActive(product.id, !product.isActive).pipe(finalize(() => this.busyId.set(null))).subscribe({
      next: updated => this.products.update(list => list?.map(item => item.id === updated.id ? updated : item)),
      error: error => this.errorMessage.set(error.error?.message ?? 'Could not update the product.')
    });
  }

  /** ASP.NET Core returns { errors: { Field: ["message"] } } for model validation failures. */
  private firstValidationError(error: { error?: { errors?: Record<string, string[]> } }): string | undefined {
    const errors = error.error?.errors;
    return errors ? Object.values(errors)[0]?.[0] : undefined;
  }
}
