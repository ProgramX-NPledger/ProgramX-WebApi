import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

export const scoutsServiceId = '1stmarown-scouts';
export const scoutsThemeColour = '#4d2177';
const storageKey = 'programx.service.scouts';

/** The `service` query parameter is a navigation context, not an authorisation credential. */
export function enableScoutsFromUrl(search: string): void {
  if (new URLSearchParams(search).get('service') === scoutsServiceId) {
    window.sessionStorage.setItem(storageKey, 'true');
  }
}

export function isScoutsEnabled(): boolean {
  return window.sessionStorage.getItem(storageKey) === 'true';
}

export function scoutsPermalink(type: string, id: string): string {
  const url = new URL(`/scouts/${encodeURIComponent(type)}/${encodeURIComponent(id)}`, window.location.origin);
  url.searchParams.set('service', scoutsServiceId);
  return url.toString();
}

export const scoutsGuard: CanActivateFn = () => {
  enableScoutsFromUrl(window.location.search);
  return isScoutsEnabled() ? true : inject(Router).createUrlTree(['/']);
};
