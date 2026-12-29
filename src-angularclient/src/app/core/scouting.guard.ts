import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { api } from './api';

export const scoutingGuard: CanActivateFn = async (_route, state) => {
  const router = inject(Router);
  const signIn = router.createUrlTree(['/signin'], { queryParams: { returnUrl: state.url } });
  try {
    const identity = await api.getCurrentUser();
    return identity?.roles?.includes('scouting') ? true : signIn;
  } catch {
    return signIn;
  }
};
