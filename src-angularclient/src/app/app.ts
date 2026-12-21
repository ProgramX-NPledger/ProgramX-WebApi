import { Component, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import {
  LucideChevronDown,
  LucideHouse,
  LucideLogIn,
  LucideLogOut,
  LucideMoon,
  LucidePanelsTopLeft,
  LucideSun
} from '@lucide/angular';
import { api } from './core/api';
import type { UserIdentity } from './core/api-contract';

@Component({
  selector: 'app-root',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    LucideHouse,
    LucidePanelsTopLeft,
    LucideLogIn,
    LucideLogOut,
    LucideChevronDown,
    LucideSun,
    LucideMoon
  ],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App {
  protected readonly isAuthPage = signal(this.authRouteFromPath());
  protected readonly currentUser = signal<UserIdentity | null>(null);
  protected readonly isDark = signal(false);
  protected readonly signOutError = signal('');
  protected readonly scoutsActivated = signal(window.sessionStorage.getItem('programx.scoutsActivated') === 'true');
  protected readonly activeService = signal<'home' | 'scouts' | 'other'>('other');

  constructor(private readonly router: Router) {
    this.applySavedTheme();
    this.updateNavigation(window.location.pathname + window.location.search);
    void this.refreshIdentity();
    this.router.events.subscribe((event) => {
      if (event instanceof NavigationEnd) {
        this.isAuthPage.set(this.authRouteFromPath());
        this.signOutError.set('');
        this.updateNavigation(event.urlAfterRedirects);
        void this.refreshIdentity();
      }
    });
  }

  protected initials(identity: UserIdentity | null): string {
    if (!identity) {
      return 'PX';
    }
    return identity.username
      .split('.')
      .map((part) => part.charAt(0).toUpperCase())
      .join('');
  }

  protected toggleTheme(): void {
    this.isDark.update((value) => !value);
    this.applyTheme();
  }

  protected async signOut(): Promise<void> {
    this.signOutError.set('');
    try {
      await api.signOut();
      this.currentUser.set(null);
      await this.router.navigateByUrl('/signin');
    } catch (error) {
      this.signOutError.set(error instanceof Error ? error.message : 'Sign out failed. Try again.');
    }
  }

  private authRouteFromPath(): boolean {
    return window.location.pathname === '/signin';
  }

  private updateNavigation(url: string): void {
    const parsed = this.router.parseUrl(url);
    const path = parsed.root.children['primary']?.segments.map((segment) => segment.path).join('/') ?? '';
    const scoutsSelected = parsed.queryParams['service'] === '1stmarown-scouts';
    if (scoutsSelected) {
      window.sessionStorage.setItem('programx.scoutsActivated', 'true');
      this.scoutsActivated.set(true);
    }
    this.activeService.set(path.startsWith('scouts/') || (path === '' && scoutsSelected)
      ? 'scouts'
      : path === '' ? 'home' : 'other');
  }

  private async refreshIdentity(): Promise<void> {
    try {
      this.currentUser.set(await api.getCurrentUser());
    } catch {
      this.currentUser.set(null);
    }
  }

  private applySavedTheme(): void {
    const savedTheme = window.localStorage.getItem('programx.theme');
    this.isDark.set(savedTheme ? savedTheme === 'dark' : window.matchMedia('(prefers-color-scheme: dark)').matches);
    this.applyTheme();
  }

  private applyTheme(): void {
    const theme = this.isDark() ? 'dark' : 'light';
    document.documentElement.setAttribute('data-theme', theme);
    window.localStorage.setItem('programx.theme', theme);
  }
}
