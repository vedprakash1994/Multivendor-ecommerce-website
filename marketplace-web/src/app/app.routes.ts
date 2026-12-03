import { Routes } from '@angular/router';
import { authGuard } from './auth/auth.guard';

export const routes: Routes = [
  { path: '', loadComponent: () => import('./home/home.component').then(module => module.HomeComponent) },
  { path: 'sign-in', loadComponent: () => import('./auth/sign-in/sign-in.component').then(module => module.SignInComponent) },
  { path: 'register', loadComponent: () => import('./auth/register/register.component').then(module => module.RegisterComponent) },
  { path: 'account', canActivate: [authGuard], loadComponent: () => import('./account/account.component').then(module => module.AccountComponent) },
  { path: '**', redirectTo: '' }
];
