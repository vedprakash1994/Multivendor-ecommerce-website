import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { AuthService } from '../auth/auth.service';

@Component({
  selector: 'app-account',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './account.component.html',
  styleUrl: './account.component.scss'
})
export class AccountComponent {
  private readonly router = inject(Router);
  readonly auth = inject(AuthService);
  readonly user = toSignal(this.auth.loadCurrentUser().pipe(catchError(() => { this.auth.signOut(); return of(null); })), {
    initialValue: this.auth.user()
  });

  signOut(): void {
    this.auth.signOut();
    void this.router.navigateByUrl('/');
  }
}
