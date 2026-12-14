import { Component, inject, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../auth.service';

const passwordsMatch: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const password = control.get('password')?.value;
  const confirmation = control.get('confirmPassword')?.value;
  return !confirmation || password === confirmation ? null : { passwordMismatch: true };
};

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './register.component.html',
  styleUrl: './register.component.scss'
})
export class RegisterComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly auth = inject(AuthService);

  readonly submitting = signal(false);
  readonly showPassword = signal(false);
  readonly errorMessage = signal('');
  readonly form = this.formBuilder.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(12)]],
    confirmPassword: ['', Validators.required]
  }, { validators: passwordsMatch });

  togglePassword(): void { this.showPassword.update(value => !value); }

  submit(): void {
    this.errorMessage.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }

    const { email, password } = this.form.getRawValue();
    this.submitting.set(true);
    this.auth.register({ email, password }).pipe(finalize(() => this.submitting.set(false))).subscribe({
      next: () => {
        // Only follow same-site paths, never an absolute or protocol-relative URL (open redirect).
        const next = this.route.snapshot.queryParamMap.get('next');
        void this.router.navigateByUrl(next?.startsWith('/') && !next.startsWith('//') ? next : '/account');
      },
      error: error => this.errorMessage.set(error.error?.message ?? 'We could not create your account. Please try again.')
    });
  }
}
