import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';
import { api } from './core/api';

describe('App', () => {
  beforeEach(async () => {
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
    expect(root.querySelector('.rail a[href="/administration"]')).toBeNull();
    expect(root.querySelector('.rail a[href="/signin"]')).toBeNull();
  });

  it('hides administration from a normal user', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'user',
      email: 'user@example.test',
      role: 'normal'
    });
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.rail a[href="/"]')).not.toBeNull();
    expect(root.querySelector('.rail a[href="/administration"]')).toBeNull();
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
      role: 'admin'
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
