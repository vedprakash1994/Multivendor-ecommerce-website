import { DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../auth/auth.service';
import { Roles } from '../../auth/roles';
import { SellerApplication, SellerLimits } from '../seller.models';
import { SellerService } from '../seller.service';

@Component({
  selector: 'app-become-seller',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, DatePipe],
  templateUrl: './become-seller.component.html',
  styleUrl: './become-seller.component.scss'
})
export class BecomeSellerComponent implements OnInit {
  private readonly sellers = inject(SellerService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);
  readonly auth = inject(AuthService);
  readonly limits = SellerLimits;
  readonly roles = Roles;

  /** undefined = still loading, null = has not applied yet. */
  readonly application = signal<SellerApplication | null | undefined>(undefined);
  readonly submitting = signal(false);
  readonly errorMessage = signal('');

  readonly form = this.formBuilder.nonNullable.group({
    shopName: ['', [Validators.required, Validators.minLength(SellerLimits.shopNameMin), Validators.maxLength(SellerLimits.shopNameMax)]],
    description: ['', [Validators.maxLength(SellerLimits.descriptionMax)]]
  });

  ngOnInit(): void {
    this.sellers.getMine().subscribe({
      next: application => {
        this.application.set(application);
        if (application?.status === 'Rejected')
          this.form.setValue({ shopName: application.shopName, description: application.description });
      },
      error: () => { this.application.set(null); this.errorMessage.set('We could not load your application. Please try again.'); }
    });
  }

  canApply(): boolean {
    const application = this.application();
    return this.auth.hasRole(Roles.Customer) && (application === null || application?.status === 'Rejected');
  }

  submit(): void {
    this.errorMessage.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.submitting.set(true);
    this.sellers.apply(this.form.getRawValue()).pipe(finalize(() => this.submitting.set(false))).subscribe({
      next: application => this.application.set(application),
      error: error => this.errorMessage.set(error.error?.message ?? 'We could not send your application. Please try again.')
    });
  }

  /** The JWT still says Customer until the user signs in again after approval. */
  signInAgain(): void {
    this.auth.signOut();
    void this.router.navigate(['/sign-in'], { queryParams: { returnUrl: '/account' } });
  }
}
