import { DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { SellerApplication, SellerLimits, SellerStatus } from '../../sellers/seller.models';
import { SellerService } from '../../sellers/seller.service';

@Component({
  selector: 'app-seller-applications',
  standalone: true,
  imports: [DatePipe, ReactiveFormsModule, RouterLink],
  templateUrl: './seller-applications.component.html',
  styleUrl: './seller-applications.component.scss'
})
export class SellerApplicationsComponent implements OnInit {
  private readonly sellers = inject(SellerService);

  readonly filters: { label: string; value: SellerStatus | null }[] = [
    { label: 'Pending', value: 'Pending' },
    { label: 'Approved', value: 'Approved' },
    { label: 'Rejected', value: 'Rejected' },
    { label: 'All', value: null }
  ];
  readonly status = signal<SellerStatus | null>('Pending');
  readonly applications = signal<SellerApplication[] | undefined>(undefined);
  readonly busyId = signal<string | null>(null);
  readonly rejectingId = signal<string | null>(null);
  readonly errorMessage = signal('');
  readonly reason = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(SellerLimits.rejectionReasonMax)]
  });

  ngOnInit(): void { this.load(); }

  setFilter(value: SellerStatus | null): void {
    this.status.set(value);
    this.load();
  }

  load(): void {
    this.applications.set(undefined);
    this.sellers.list(this.status()).subscribe({
      next: applications => this.applications.set(applications),
      error: () => { this.applications.set([]); this.errorMessage.set('Could not load applications.'); }
    });
  }

  approve(application: SellerApplication): void {
    this.run(application.id, this.sellers.approve(application.id));
  }

  startReject(application: SellerApplication): void {
    this.reason.reset('');
    this.rejectingId.set(application.id);
  }

  confirmReject(application: SellerApplication): void {
    if (this.reason.invalid) { this.reason.markAsTouched(); return; }
    this.run(application.id, this.sellers.reject(application.id, this.reason.value.trim()));
  }

  private run(id: string, action: ReturnType<SellerService['approve']>): void {
    this.errorMessage.set('');
    this.busyId.set(id);
    action.pipe(finalize(() => this.busyId.set(null))).subscribe({
      next: () => { this.rejectingId.set(null); this.load(); },
      error: error => this.errorMessage.set(error.error?.message ?? 'The action failed. Please try again.')
    });
  }
}
