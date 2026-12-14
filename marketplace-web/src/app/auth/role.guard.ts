import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { Role } from './roles';

/**
 * Route guard for role-based pages, e.g. canActivate: [roleGuard(Roles.Admin)].
 * This only improves the user experience; the API still enforces every rule,
 * because anything in the browser can be bypassed.
 */
export const roleGuard = (...allowedRoles: Role[]): CanActivateFn => (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.isAuthenticated())
    return router.createUrlTree(['/sign-in'], { queryParams: { returnUrl: state.url } });

  return auth.hasRole(...allowedRoles) ? true : router.createUrlTree(['/']);
};
