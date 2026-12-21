import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';
import { api } from './core/api';

describe('App', () => {
  beforeEach(async () => {
    window.sessionStorage.removeItem('programx.scoutsActivated');
    Object.defineProperty(window, 'matchMedia', {
      configurable: true,
      value: (query: string): MediaQueryList => ({
        matches: false,
        media: query,
        onchange: null,
        addListener: () => undefined,
        removeListener: () => undefined,
        addEventListener: () => undefined,
        removeEventListener: () => undefined,
        dispatchEvent: () => false
      })
    });
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter(routes)]
    }).compileComponents();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders the ProgramX shell and its application rail', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.brand-lockup')?.textContent).toContain('ProgramX');
    expect(root.querySelectorAll('.rail-link')).toHaveLength(1);
    expect(root.querySelector('.rail a[href="/"]')).not.toBeNull();
    expect(root.querySelector('.scouts-rail-link')).toBeNull();
    expect(root.querySelector('.rail a[href="/administration"]')).toBeNull();
    expect(root.querySelector('.rail a[href="/signin"]')).toBeNull();
  });

  it('activates the Scouts tab from the query string even when activities fail', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listScoutsActivities').mockRejectedValue(new Error('OSM unavailable'));
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue([]);
    vi.spyOn(api, 'getScoutsActivity').mockRejectedValue(new Error('Activity unavailable'));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.scouts-rail-link')).toBeNull();
    expect(root.textContent).not.toContain('Programme dashboard');
    expect(root.querySelector('.rail a[href="/"]')?.getAttribute('aria-current')).toBe('page');

    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.textContent).toContain('Programme dashboard');
    expect(root.textContent).toContain('OSM unavailable');
    expect(root.textContent).toContain('Files unavailable');
    expect(root.querySelector('.scouts-rail-link')).not.toBeNull();
    expect(root.querySelector('.scouts-rail-link img')?.getAttribute('src')).toBe('scouts-logo.png');
    expect(root.querySelector('.scouts-rail-link')?.getAttribute('aria-current')).toBe('page');
    expect(root.querySelector('.rail a[href="/"]')?.getAttribute('aria-current')).toBeNull();
    expect(root.querySelector('.workspace.scouts-workspace')).not.toBeNull();

    await router.navigateByUrl('/scouts/activities/meeting/example?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.scouts-rail-link')?.getAttribute('aria-current')).toBe('page');
    expect(root.querySelector('.workspace.scouts-workspace')).not.toBeNull();

    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.textContent).not.toContain('Programme dashboard');
    expect(root.querySelector('.scouts-rail-link')).not.toBeNull();
    expect(root.querySelector('.scouts-rail-link')?.getAttribute('aria-current')).toBeNull();
    expect(root.querySelector('.rail a[href="/"]')?.getAttribute('aria-current')).toBe('page');
    expect(root.querySelector('.workspace.scouts-workspace')).toBeNull();
  });

  it('shows the Scouts tab for an account with the Scouts role', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'scout',
      email: 'scout@example.test',
      role: 'normal',
      hasScoutsRole: true
    });
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('.scouts-rail-link')).not.toBeNull();
  });

  it('hides administration from a normal user', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'user',
      email: 'user@example.test',
      role: 'normal',
      hasScoutsRole: false
    });
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.rail a[href="/"]')).not.toBeNull();
    expect(root.querySelector('.rail a[href="/administration"]')).toBeNull();
    expect(root.querySelector('.scouts-rail-link')).toBeNull();
  });

  it('offers sign in to a guest without signing out', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    const signOut = vi.spyOn(api, 'signOut').mockResolvedValue();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const link = root.querySelector<HTMLAnchorElement>('.dropdown-content a');
    expect(link?.textContent).toContain('Sign in');
    expect(link?.getAttribute('href')).toBe('/signin');
    expect(root.querySelector('.profile-trigger')?.getAttribute('aria-label')).toBe('Profile and sign in');

    link?.click();
    expect(navigate).toHaveBeenCalled();
    expect(signOut).not.toHaveBeenCalled();
  });

  it('offers sign out to an authenticated user', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'admin',
      email: 'admin@example.test',
      role: 'admin',
      hasScoutsRole: false
    });
    const signOut = vi.spyOn(api, 'signOut').mockResolvedValue();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const button = root.querySelector<HTMLButtonElement>('.dropdown-content button');
    expect(root.querySelector('.rail a[href="/administration"]')).not.toBeNull();
    expect(button?.textContent).toContain('Sign out');
    expect(root.querySelector('.profile-trigger')?.getAttribute('aria-label')).toBe('Profile and sign out');

    button?.click();
    await fixture.whenStable();
    expect(signOut).toHaveBeenCalledOnce();
    expect(navigate).toHaveBeenCalledWith('/signin');
    fixture.detectChanges();
    expect(root.querySelector('.rail a[href="/administration"]')).toBeNull();
  });
});
