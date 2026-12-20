import { Component, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import {
  LucideChevronDown,
  LucideHouse,
  LucideLogIn,
  LucideLogOut,
  LucideMoon,
  LucidePanelsTopLeft,
  LucideSun,
  LucideTent
} from '@lucide/angular';
import { api } from './core/api';
import { enableScoutsFromUrl, isScoutsEnabled, scoutsThemeColour } from './core/scouts-session';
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
    LucideMoon,
    LucideTent
  ],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App {
  protected readonly isAuthPage = signal(this.authRouteFromPath());
  protected readonly currentUser = signal<UserIdentity | null>(null);
  protected readonly isDark = signal(false);
  protected readonly signOutError = signal('');
  protected readonly scoutsEnabled = signal(false);
  protected readonly scoutsColour = scoutsThemeColour;

  constructor(private readonly router: Router) {
    enableScoutsFromUrl(window.location.search);
    this.scoutsEnabled.set(isScoutsEnabled());
    this.applySavedTheme();
    void this.refreshIdentity();
    this.router.events.subscribe((event) => {
      if (event instanceof NavigationEnd) {
        enableScoutsFromUrl(window.location.search);
        this.scoutsEnabled.set(isScoutsEnabled());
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
