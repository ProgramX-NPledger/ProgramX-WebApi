import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';
import { api } from './core/api';

describe('App', () => {
  beforeEach(async () => {
    window.sessionStorage.removeItem('programx.scoutingActivated');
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
    expect(root.querySelector('.brand-lockup')?.textContent).toContain('Program.X platform');
    expect(root.querySelectorAll('.rail-link')).toHaveLength(1);
    expect(root.querySelector('.rail a[href="/"]')).not.toBeNull();
    expect(root.querySelector('.scouts-rail-link')).toBeNull();
    expect(root.querySelector('.scout-scores-rail-link')).toBeNull();
    expect(root.querySelector('.rail a[href="/administration"]')).toBeNull();
    expect(root.querySelector('.rail a[href="/signin"]')).toBeNull();
  });

  it('activates both applications for the session from app=scouting even when activities fail', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockRejectedValue(new Error('OSM unavailable'));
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

    await router.navigateByUrl('/?app=scouting');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.scouts-rail-link')).not.toBeNull();
    expect(root.querySelector('.scout-scores-rail-link')).not.toBeNull();

    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.textContent).toContain('Programme dashboard');
    expect(root.textContent).toContain('OSM unavailable');
    expect(root.textContent).toContain('Files unavailable');
    expect(root.querySelector('.scouts-rail-link')).not.toBeNull();
    expect(root.querySelector('.scouts-rail-link .scouts-logo')?.getAttribute('aria-hidden')).toBe('true');
    expect(root.querySelector('.scouts-rail-link')?.getAttribute('aria-current')).toBe('page');
    expect(root.querySelector('.rail a[href="/"]')?.getAttribute('aria-current')).toBeNull();
    expect(root.querySelector('.workspace.scouts-workspace')).not.toBeNull();
    expect(root.querySelector('.workspace.scout-scores-workspace')).toBeNull();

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

    await router.navigateByUrl('/scout-scores');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('app-scout-scores-page h1')?.textContent).toContain('Scout scores');
    expect(root.querySelector('.scout-scores-rail-link')?.getAttribute('href')).toBe('/scout-scores');
    expect(root.querySelector('.scout-scores-rail-link')?.getAttribute('aria-current')).toBe('page');
    expect(root.querySelector('.scouts-rail-link')?.getAttribute('aria-current')).toBeNull();
    expect(root.querySelector('.workspace.scout-scores-workspace')).not.toBeNull();
    expect(root.querySelector('.workspace.scouts-workspace')).toBeNull();
    expect(window.sessionStorage.getItem('programx.scoutingActivated')).toBe('true');
  });

  it('shows both applications for an account with the Scouts role', async () => {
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
    expect((fixture.nativeElement as HTMLElement).querySelector('.scout-scores-rail-link')).not.toBeNull();
  });

  it('restores both applications from the session', async () => {
    window.sessionStorage.setItem('programx.scoutingActivated', 'true');
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.scouts-rail-link')).not.toBeNull();
    expect(root.querySelector('.scout-scores-rail-link')).not.toBeNull();
  });

  it('remembers activation when a navigation redirects and drops the query parameter', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    await router.navigateByUrl('/administration?app=scouting');
    expect(router.url).toContain('/signin');
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.scouts-rail-link')).not.toBeNull();
    expect(root.querySelector('.scout-scores-rail-link')).not.toBeNull();
  });

  it('does not activate applications for other query parameters', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue([]);
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?app=other&service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.scouts-rail-link')).toBeNull();
    expect(root.querySelector('.scout-scores-rail-link')).toBeNull();
    expect(window.sessionStorage.getItem('programx.scoutingActivated')).toBeNull();
  });

  it('renders every upcoming meeting and event returned by the API', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    const activities = Array.from({ length: 101 }, (_, index) => ({
      id: `${index}`, type: index % 2 === 0 ? 'meeting' as const : 'event' as const,
      title: `Activity ${index}`, date: '2099-01-02'
    }));
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue(activities);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue([]);
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const cards = (fixture.nativeElement as HTMLElement).querySelectorAll('.activity-card');
    expect(cards).toHaveLength(101);
    expect(cards[0].textContent).toContain('Activity 0');
    expect(cards[100].textContent).toContain('Activity 100');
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
    expect(root.querySelector('.scout-scores-rail-link')).toBeNull();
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
    expect(root.querySelector('.scouts-rail-link')).not.toBeNull();
    expect(root.querySelector('.scout-scores-rail-link')).not.toBeNull();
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
