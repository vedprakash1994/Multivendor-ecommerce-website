import { Routes } from '@angular/router';
import { authGuard } from './auth/auth.guard';
import { roleGuard } from './auth/role.guard';
import { Roles } from './auth/roles';

export const routes: Routes = [
  { path: '', loadComponent: () => import('./home/home.component').then(module => module.HomeComponent) },
  { path: 'sign-in', loadComponent: () => import('./auth/sign-in/sign-in.component').then(module => module.SignInComponent) },
  { path: 'register', loadComponent: () => import('./auth/register/register.component').then(module => module.RegisterComponent) },
  { path: 'account', canActivate: [authGuard], loadComponent: () => import('./account/account.component').then(module => module.AccountComponent) },
  { path: 'become-seller', canActivate: [authGuard], loadComponent: () => import('./sellers/become-seller/become-seller.component').then(module => module.BecomeSellerComponent) },
  { path: 'admin/seller-applications', canActivate: [roleGuard(Roles.Admin)], loadComponent: () => import('./admin/seller-applications/seller-applications.component').then(module => module.SellerApplicationsComponent) },
  { path: 'seller/products', canActivate: [roleGuard(Roles.Seller)], loadComponent: () => import('./seller/products/seller-products.component').then(module => module.SellerProductsComponent) },
  { path: 'cart', canActivate: [authGuard], loadComponent: () => import('./cart/cart.component').then(module => module.CartComponent) },
  { path: 'orders', canActivate: [authGuard], loadComponent: () => import('./orders/order-list/order-list.component').then(module => module.OrderListComponent) },
  { path: 'orders/:id', canActivate: [authGuard], loadComponent: () => import('./orders/order-detail/order-detail.component').then(module => module.OrderDetailComponent) },
  { path: 'seller/assistant', canActivate: [roleGuard(Roles.Seller)], loadComponent: () => import('./seller/assistant/seller-assistant.component').then(module => module.SellerAssistantComponent) },
  { path: 'seller/orders', canActivate: [roleGuard(Roles.Seller)], loadComponent: () => import('./seller/orders/seller-orders.component').then(module => module.SellerOrdersComponent) },
  { path: 'assistant', loadComponent: () => import('./assistant/assistant.component').then(module => module.AssistantComponent) },
  { path: '**', redirectTo: '' }
];
