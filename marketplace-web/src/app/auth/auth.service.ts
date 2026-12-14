import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { AuthPayload, AuthResponse, CurrentUser } from './auth.models';
import { Role, Roles } from './roles';
import { CartService } from '../cart/cart.service';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly cart = inject(CartService);
  private readonly apiUrl = 'http://localhost:5001/api/auth';
  private readonly tokenState = signal<string | null>(null);
  private readonly userState = signal<CurrentUser | null>(null);

  readonly accessToken = this.tokenState.asReadonly();
  readonly user = this.userState.asReadonly();
  readonly isAuthenticated = computed(() => this.tokenState() !== null);
  readonly isSeller = computed(() => this.userState()?.role === Roles.Seller);
  readonly isAdmin = computed(() => this.userState()?.role === Roles.Admin);

  hasRole(...roles: Role[]): boolean {
    const role = this.userState()?.role;
    return role !== undefined && (roles as string[]).includes(role);
  }

  register(payload: AuthPayload): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/register`, payload).pipe(tap(response => this.accept(response)));
  }

  login(payload: AuthPayload): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/login`, payload).pipe(tap(response => this.accept(response)));
  }

  loadCurrentUser(): Observable<CurrentUser> {
    return this.http.get<CurrentUser>(`${this.apiUrl}/me`).pipe(tap(user => this.userState.set(user)));
  }

  signOut(): void {
    this.cart.clear();
    this.tokenState.set(null);
    this.userState.set(null);
  }

  private accept(response: AuthResponse): void {
    this.tokenState.set(response.accessToken);
    this.userState.set({ userId: response.userId, email: response.email, role: response.role });
  }
}
