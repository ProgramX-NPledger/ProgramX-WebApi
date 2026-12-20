import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { api } from './api';

export const administratorGuard: CanActivateFn = async () => {
  const router = inject(Router);
  try {
    const identity = await api.getCurrentUser();
    return identity?.role === 'admin'
      ? true
      : router.createUrlTree(['/signin'], { queryParams: { returnUrl: '/administration' } });
  } catch {
    return router.createUrlTree(['/signin'], { queryParams: { returnUrl: '/administration' } });
  }
};
