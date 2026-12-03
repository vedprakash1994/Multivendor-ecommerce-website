import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { AuthPayload, AuthResponse, CurrentUser } from './auth.models';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = 'https://localhost:7001/api/auth';
  private readonly tokenState = signal<string | null>(null);
  private readonly userState = signal<CurrentUser | null>(null);

  readonly accessToken = this.tokenState.asReadonly();
  readonly user = this.userState.asReadonly();
  readonly isAuthenticated = computed(() => this.tokenState() !== null);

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
    this.tokenState.set(null);
    this.userState.set(null);
  }

  private accept(response: AuthResponse): void {
    this.tokenState.set(response.accessToken);
    this.userState.set({ userId: response.userId, email: response.email, role: response.role });
  }
}
