import { isDevMode, Component, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import {
  LucideChevronDown,
  LucideCircleUserRound,
  LucideHouse,
  LucideLogOut,
  LucideMoon,
  LucidePanelsTopLeft,
  LucideSun
} from '@lucide/angular';
import { api } from './core/api';
import type { PreviewDataState, UserIdentity } from './core/api-contract';

@Component({
  selector: 'app-root',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    LucideHouse,
    LucidePanelsTopLeft,
    LucideCircleUserRound,
    LucideLogOut,
    LucideChevronDown,
    LucideSun,
    LucideMoon
  ],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App {
  protected readonly api = api;
  protected readonly isDevelopment = isDevMode();
  protected readonly isAuthPage = signal(this.authRouteFromPath());
  protected readonly currentUser = signal<UserIdentity | null>(null);
  protected readonly isDark = signal(false);
  protected readonly signOutError = signal('');

  constructor(private readonly router: Router) {
    this.applySavedTheme();
    void this.refreshIdentity();
    this.router.events.subscribe((event) => {
      if (event instanceof NavigationEnd) {
        this.isAuthPage.set(this.authRouteFromPath());
        this.signOutError.set('');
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

  protected selectPreviewState(event: Event): void {
    const select = event.target as HTMLSelectElement;
    api.setPreviewState(select.value as PreviewDataState);
    window.location.reload();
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
    return window.location.pathname === '/signin' || window.location.pathname === '/create-account';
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
