import { Component, signal } from '@angular/core';
import { NavigationEnd, NavigationStart, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import {
  LucideChevronDown,
  LucideAward,
  LucideChartColumn,
  LucideHouse,
  LucideLogIn,
  LucideLogOut,
  LucideMoon,
  LucidePanelsTopLeft,
  LucideSun
} from '@lucide/angular';
import { api } from './core/api';
import type { UserIdentity } from './core/api-contract';
import { pageVisits } from './core/page-visits';
import { SlowLoadingBannerComponent } from './shared/slow-loading-banner.component';

@Component({
  selector: 'app-root',
  imports: [
    SlowLoadingBannerComponent,
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    LucideHouse,
    LucidePanelsTopLeft,
    LucideLogIn,
    LucideLogOut,
    LucideChevronDown,
    LucideAward,
    LucideChartColumn,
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
  protected readonly scoutingActivated = signal(window.sessionStorage.getItem('programx.scoutingActivated') === 'true');
  protected readonly activeService = signal<'home' | 'scouts' | 'scout-scores' | 'scout-requests' | 'other'>('other');
  private initialNavigation = true;

  constructor(private readonly router: Router) {
    this.applySavedTheme();
    this.updateNavigation(window.location.pathname + window.location.search);
    void this.refreshIdentity();
    document.addEventListener('click', (event) => this.recordParentPortalNavigation(event));
    document.addEventListener('auxclick', (event) => event.button === 1 && this.recordParentPortalNavigation(event));
    this.router.events.subscribe((event) => {
      if (event instanceof NavigationStart) {
        this.activateScoutingFromUrl(event.url);
      }
      if (event instanceof NavigationEnd) {
        const initialNavigation = this.initialNavigation;
        this.initialNavigation = false;
        void pageVisits.record(event.url, initialNavigation).catch(() => {
          console.error('Page visit could not be recorded.');
        });
        this.isAuthPage.set(this.authRouteFromPath());
        this.signOutError.set('');
        this.updateNavigation(event.urlAfterRedirects);
        void this.refreshIdentity();
      }
    });
  }

  private recordParentPortalNavigation(event: MouseEvent): void {
    const link = (event.target as Element | null)?.closest?.('a[href]');
    if (!link || new URL((link as HTMLAnchorElement).href, window.location.origin).origin !== 'https://www.onlinescoutmanager.co.uk') {
      return;
    }
    void pageVisits.record(this.router.url, false, true).catch(() => {
      console.error('Parent Portal navigation could not be recorded.');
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
    this.activateScoutingFromUrl(url);
    const parsed = this.router.parseUrl(url);
    const path = parsed.root.children['primary']?.segments.map((segment) => segment.path).join('/') ?? '';
    const scoutsSelected = parsed.queryParams['service'] === '1stmarown-scouts';
    this.activeService.set(path.startsWith('scouts/') || (path === '' && scoutsSelected)
      ? 'scouts'
      : path === 'scout-scores' ? 'scout-scores' : path === 'scout-requests' ? 'scout-requests' : path === '' ? 'home' : 'other');
  }

  private activateScoutingFromUrl(url: string): void {
    if (this.router.parseUrl(url).queryParams['app'] === 'scouting') {
      window.sessionStorage.setItem('programx.scoutingActivated', 'true');
      this.scoutingActivated.set(true);
    }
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
