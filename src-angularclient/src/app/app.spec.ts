import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';
import { api } from './core/api';
import type { DashboardActivityExtra, UpcomingScoutsActivity } from './core/api-contract';
import { ApiRequestError, LiveApiClient } from './core/live-api';
import { githubStatus } from './core/github-status';
import { pageVisits } from './core/page-visits';
import { communicationStatus } from './core/communication-status';
import { ScoutsDashboardComponent } from './features/scouts/scouts-dashboard.component';
import jsQR from 'jsqr';

describe('App', () => {
  beforeEach(async () => {
    vi.spyOn(pageVisits, 'record').mockResolvedValue();
    window.localStorage.removeItem('programx.accessToken');
    vi.spyOn(api, 'getHealth').mockResolvedValue({ status: 'healthy', services: { database: 'healthy' } });
    vi.spyOn(api, 'getOsmStatus').mockResolvedValue({ health: 'healthy', latestCachedAt: null, requestedScopes: null, grantedScopes: null });
    vi.spyOn(githubStatus, 'getWorkflow').mockResolvedValue({
      runId: '123', commit: 'b'.repeat(40), status: 'success', frontendBuild: 'success', apiBuild: 'success'
    });

    vi.spyOn(githubStatus, 'getDeployment').mockResolvedValue(null);
    vi.spyOn(githubStatus, 'getDeploymentTime').mockResolvedValue(null);
    vi.spyOn(api, 'listScoutsFiles').mockRejectedValue(new Error('Files unavailable'));
    vi.spyOn(api, 'listScoutMessages').mockResolvedValue([]);
    vi.spyOn(api, 'listScoutScoreTerms').mockResolvedValue([]);
    vi.spyOn(api, 'listUpcomingScoutsFiles').mockResolvedValue([]);
    vi.spyOn(api, 'getMeetingSchedule').mockResolvedValue({
      preparation: null, startOfMeeting: null, games: null, activity: null, endOfMeeting: null, activities: [], staffing: null
    });
    vi.spyOn(api, 'listUpcomingActivitiesWithFiles').mockResolvedValue([]);
    vi.spyOn(api, 'listUpcomingAtHome').mockResolvedValue([]);
    vi.spyOn(api, 'getDashboardActivityExtra').mockResolvedValue({
      description: null, enabled: false, badges: [], hasFiles: false, startTime: null, endTime: null
    });
    vi.spyOn(api, 'listDashboardActivityExtras').mockImplementation(async onItem => {
      const activities: UpcomingScoutsActivity[] = await vi.mocked(api.listUpcomingScoutsActivities).mock.results.at(-1)?.value ?? [];
      await Promise.all(activities.flatMap(activity =>
        (activity.type === 'event'
          ? ['description', 'at-home', 'files', 'badges'] as const
          : ['description', 'at-home', 'files'] as const).map(async kind => {
          try {
            const extra = await api.getDashboardActivityExtra(activity.type, activity.id, kind);
            onItem({ type: activity.type, id: activity.id, kind, extra, correlationId: null });
          } catch (error) {
            onItem({ type: activity.type, id: activity.id, kind, extra: null,
              correlationId: error instanceof ApiRequestError ? error.correlationId ?? null : null });
          }
        })));
    });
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
    window.localStorage.removeItem('programx.accessToken');
  });

  it('records initial and subsequent page navigations', async () => {
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?app=scouting&service=1stmarown-scouts');
    await router.navigateByUrl('/scout-scores?src=whatsapp');
    expect(pageVisits.record).toHaveBeenNthCalledWith(1, '/?app=scouting&service=1stmarown-scouts', true);
    expect(pageVisits.record).toHaveBeenNthCalledWith(2, '/scout-scores?src=whatsapp', false);
  });

  it('displays the slow loading status on both the app and sign-in pages', async () => {
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/signin');
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('app-sign-in-page')?.textContent)
      .toContain('your username is recorded and kept with these records for 12 months');

    vi.useFakeTimers();
    const stop = communicationStatus.start();
    vi.advanceTimersByTime(5000);
    fixture.detectChanges();
    const banner = fixture.nativeElement.querySelector('app-slow-loading-banner [role="status"]') as HTMLElement;
    expect(banner.getAttribute('aria-hidden')).toBe('false');
    expect(banner.textContent).toBeTruthy();
    stop();
    vi.advanceTimersByTime(0);
    fixture.detectChanges();
    expect(banner.getAttribute('aria-hidden')).toBe('true');
    vi.useRealTimers();

    await router.navigateByUrl('/');
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('app-slow-loading-banner [role="status"]')).not.toBeNull();
  });

  it('shows the home page to guests without requesting the protected catalog', async () => {
    vi.mocked(api.getHealth).mockRestore();
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify({ status: 'healthy', services: { database: 'healthy' } }), { status: 200 }));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('#welcome-heading')?.textContent).toContain('Welcome, Guest');
    expect(root.textContent).not.toMatch(/district|programme resources/i);
    expect(root.querySelector('app-home-page')?.textContent).not.toMatch(/services/i);
    expect(root.querySelector('app-home-page a[href="/signin"]')?.textContent).toContain('Sign in');
    expect(root.querySelector('app-home-page a[href="/administration"]')).toBeNull();
    expect(root.querySelector('#service-catalog')).toBeNull();
    expect(root.querySelector('.access-card')).toBeNull();
    expect(root.querySelector('app-home-page [role="alert"]')).toBeNull();
    expect(fetchMock).toHaveBeenCalledOnce();
    expect(String(fetchMock.mock.calls[0][0])).toContain('/api/health');
    expect(fetchMock.mock.calls.some(([url]) => String(url).endsWith('/api/home'))).toBe(false);
    expect(root.querySelector('.health-panel dd[role="status"]')?.textContent).toContain('Healthy');
    expect(root.querySelector('.health-panel')?.textContent).toContain('database');
    expect(root.querySelectorAll('.health-panel .px-status--success')).toHaveLength(3);
  });

  it('shows loading while the health check is pending', async () => {
    let resolveHealth!: (result: { status: string; services: Record<string, string> }) => void;
    vi.mocked(api.getHealth).mockReturnValue(new Promise(resolve => { resolveHealth = resolve; }));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/');
    fixture.detectChanges();
    const panel = (fixture.nativeElement as HTMLElement).querySelector('.health-panel');
    expect(panel?.textContent).toContain('Checking health');
    expect((panel?.querySelector('button') as HTMLButtonElement).disabled).toBe(true);
    resolveHealth({ status: 'healthy', services: { database: 'healthy' } });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(panel?.querySelector('dd[role="status"]')?.textContent).toContain('Healthy');
  });

  it('shows the guest home with a notice when a session expires', async () => {
    window.localStorage.setItem('programx.accessToken', 'expired-test-token');
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 401 }));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('#welcome-heading')?.textContent).toContain('Welcome, Guest');
    expect(root.querySelector('app-home-page [role="status"]')?.textContent).toContain('session has expired');
    expect(root.querySelector('app-home-page [role="alert"]')).toBeNull();
    expect(window.localStorage.getItem('programx.accessToken')).toBeNull();
  });

  it('still reports failures loading an authenticated home page', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockRejectedValue(new Error('Home service unavailable'));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('app-home-page [role="alert"]')?.textContent)
      .toContain('Home service unavailable');
    expect((fixture.nativeElement as HTMLElement).querySelector('.health-panel dd[role="status"]')?.textContent)
      .toContain('Healthy');
  });

  it('keeps the authenticated home catalog available', async () => {
    const user = { username: 'scout', email: 'scout@example.test', role: 'normal' as const, hasScoutsRole: true, roles: ['normal', 'scouting'] };
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(user);
    vi.spyOn(api, 'getHome').mockResolvedValue({
      user, context: 'Program.X platform',
      services: [{ id: 'home', name: 'Home', friendlyName: 'Home service', status: 'Available' }]
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('#welcome-heading')?.textContent).toContain('Welcome, scout');
    expect(root.querySelector('.access-card h2')?.textContent).toContain('Your access');
    expect(root.querySelector('.access-card h3')?.textContent).toContain('Roles');
    expect(root.querySelector('.access-card')?.textContent).toContain('normal');
    expect(root.querySelector('.access-card')?.textContent).toContain('scouting');
    expect(root.querySelector('#services-heading')?.textContent).toContain('Your applications');
    expect(root.querySelector('#service-catalog')?.textContent).toContain('Home service');
    expect(root.querySelector('.health-panel dd[role="status"]')?.textContent).toContain('Healthy');
  });

  it('shows GitHub build status and this frontend deployment for guests', async () => {
    vi.mocked(githubStatus.getWorkflow).mockResolvedValue({
      runId: '123', commit: 'b'.repeat(40), status: 'in progress', frontendBuild: 'success', apiBuild: 'failure'
    });
    vi.mocked(githubStatus.getDeployment).mockResolvedValue({
      commit: 'a'.repeat(40), branch: 'main', runId: '122', runAttempt: '1'
    });
    vi.mocked(githubStatus.getDeploymentTime).mockResolvedValue('2026-12-26T01:04:47Z');
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();

    const panel = (fixture.nativeElement as HTMLElement).querySelector('.github-panel');
    expect(panel?.querySelector('#github-heading .github-icon')?.getAttribute('aria-hidden')).toBe('true');
    const workflow = panel?.querySelector('section[aria-labelledby="github-workflow-heading"]');
    const deployment = panel?.querySelector('section[aria-labelledby="github-deployment-heading"]');
    expect(workflow?.textContent).toContain('bbbbbbbbbbbb');
    expect(workflow?.textContent).not.toContain('aaaaaaaaaaaa');
    expect(deployment?.textContent).toContain('aaaaaaaaaaaa');
    expect(deployment?.textContent).not.toContain('bbbbbbbbbbbb');
    expect(panel?.textContent).toContain('Latest main workflow');
    expect(panel?.textContent).toContain('Frontend build and tests');
    expect(panel?.textContent).toContain('API build and tests');
    expect(panel?.textContent).toContain('aaaaaaaaaaaa');
    expect(panel?.textContent).toContain('bbbbbbbbbbbb');
    expect(panel?.querySelectorAll('.px-status--pending')).toHaveLength(1);
    expect(panel?.querySelectorAll('.px-status--success')).toHaveLength(1);
    expect(panel?.querySelectorAll('.px-status--error')).toHaveLength(1);
    expect(panel?.querySelector('time')?.getAttribute('datetime')).toBe('2026-12-26T01:04:47Z');
    expect(panel?.querySelector(`a[href$="/commit/${'a'.repeat(40)}"]`)).not.toBeNull();
    expect(panel?.querySelector('a[href$="/actions/runs/122"]')).not.toBeNull();
  });

  it('reports unavailable GitHub status independently and retries', async () => {
    vi.mocked(githubStatus.getWorkflow).mockRejectedValueOnce(new Error('Rate limited'));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('#welcome-heading')?.textContent).toContain('Welcome, Guest');
    expect(root.querySelector('.github-panel [role="alert"]')?.textContent).toContain('unavailable');
    expect(root.querySelector('#github-workflow-heading')?.textContent).toContain('Latest main workflow');
    expect(root.querySelector('.github-panel')?.textContent).toContain('Deployment details are not available');
    (root.querySelector('.github-panel button') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.github-panel')?.textContent).toContain('Latest main workflow');
  });

  it('retains the deployed commit if the deployment time cannot be fetched', async () => {
    vi.mocked(githubStatus.getDeployment).mockResolvedValue({
      commit: 'a'.repeat(40), branch: 'main', runId: '122', runAttempt: '1'
    });
    vi.mocked(githubStatus.getDeploymentTime).mockRejectedValue(new Error('Rate limited'));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();
    const panel = (fixture.nativeElement as HTMLElement).querySelector('.github-panel');
    expect(panel?.textContent).toContain('aaaaaaaaaaaa');
    expect(panel?.textContent).toContain('Unavailable');
  });

  it('shows an unhealthy result and retries an unavailable health check independently of Home', async () => {
    vi.mocked(api.getHealth).mockRejectedValueOnce(new Error('Network error'))
      .mockResolvedValueOnce({ status: 'unhealthy', services: { database: 'unhealthy' } });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('#welcome-heading')?.textContent).toContain('Welcome, Guest');
    expect(root.querySelector('.health-panel [role="alert"]')?.textContent).toContain('unavailable');
    expect(root.querySelector('.health-panel [role="alert"] .px-status--unknown')).not.toBeNull();
    (root.querySelector('.health-panel button') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.health-panel dd[role="status"]')?.textContent).toContain('Unhealthy');
    expect(root.querySelector('.health-panel')?.textContent).toContain('database');
    expect(root.querySelector('.health-panel')?.textContent).toContain('unhealthy');
    expect(root.querySelectorAll('.health-panel .px-status--error')).toHaveLength(2);
    expect(root.querySelectorAll('.health-panel .px-status--success')).toHaveLength(1);
  });

  it('defers health checks on the Scouts dashboard until returning to Home', async () => {
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/?service=1stmarown-scouts');
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.health-panel')).toBeNull();
    expect(root.querySelector('.github-panel')).toBeNull();
    expect(api.getHealth).not.toHaveBeenCalled();
    expect(githubStatus.getWorkflow).not.toHaveBeenCalled();
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(api.getHealth).toHaveBeenCalledOnce();
    expect(root.querySelector('.health-panel dd[role="status"]')?.textContent).toContain('Healthy');
  });

  it('validates health responses including structured HTTP 503 results', async () => {
    const response = (status: number, body: unknown) =>
      new Response(JSON.stringify(body), { status });
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      response(200, { status: 'healthy', services: { database: 'healthy' } }));
    const client = new LiveApiClient();
    expect(await client.getHealth()).toEqual({ status: 'healthy', services: { database: 'healthy' } });
    fetchMock.mockResolvedValue(response(503, { status: 'unhealthy', services: { database: 'unhealthy' } }));
    expect(await client.getHealth()).toEqual({ status: 'unhealthy', services: { database: 'unhealthy' } });
    fetchMock.mockResolvedValue(response(503, { title: 'Service Unavailable' }));
    await expect(client.getHealth()).rejects.toThrow();
    fetchMock.mockResolvedValue(response(503, { status: 'unhealthy', services: {} }));
    await expect(client.getHealth()).rejects.toThrow();
    fetchMock.mockResolvedValue(response(503, { status: 'unhealthy', services: { database: 'healthy' } }));
    await expect(client.getHealth()).rejects.toThrow();
    fetchMock.mockResolvedValue(response(502, { status: 'unhealthy', services: { database: 'unhealthy' } }));
    await expect(client.getHealth()).rejects.toThrow('Health check failed (502)');
  });

  it('renders the ProgramX shell and its application rail', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.brand-lockup')?.textContent).toContain('Program.X platform');
    expect(root.querySelectorAll('.rail-link')).toHaveLength(2);
    expect(root.querySelector('.rail a[href="/"]')).not.toBeNull();
    expect(root.querySelector('.scouts-rail-link')).toBeNull();
    expect(root.querySelector('.scout-scores-rail-link')).not.toBeNull();
    expect(root.querySelector('.rail a[href="/administration"]')).toBeNull();
    expect(root.querySelector('.rail a[href="/signin"]')).toBeNull();
  });

  it('activates both applications for the session from app=scouting even when activities fail', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockRejectedValue(new Error('OSM unavailable'));
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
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
    expect(root.textContent).not.toContain('Programme notice');
    expect(root.querySelector('a[href="https://www.onlinescoutmanager.co.uk/login.php"]')).not.toBeNull();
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

  it('lets an administrator flush the OSM cache and reports success or failure', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'admin', email: 'admin@example.test', role: 'admin', hasScoutsRole: true
    });
    vi.spyOn(api, 'listAccounts').mockResolvedValue([]);
    vi.spyOn(api, 'listServices').mockResolvedValue([]);
    const flush = vi.spyOn(api, 'flushOsmCache').mockResolvedValueOnce().mockRejectedValueOnce(new Error('Cache unavailable'));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/administration');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const button = Array.from(root.querySelectorAll<HTMLButtonElement>('button'))
      .find(item => item.textContent?.includes('Flush OSM cache'))!;
    expect(button).toBeTruthy();
    button.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(flush).toHaveBeenCalledOnce();
    expect(root.querySelector('app-administration-page [role="status"]')?.textContent).toContain('OSM cache cleared');
    button.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('[role="alert"]')?.textContent).toContain('Cache unavailable');
  });

  it('shows OSM health and cache time, and refreshes the status after a cache flush', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'admin', email: 'admin@example.test', role: 'admin', hasScoutsRole: true
    });
    vi.spyOn(api, 'listAccounts').mockResolvedValue([]);
    vi.spyOn(api, 'listServices').mockResolvedValue([]);
    vi.mocked(api.getOsmStatus)
      .mockResolvedValueOnce({ health: 'unhealthy', latestCachedAt: '2027-01-01T10:00:00Z',
        requestedScopes: ['section:event:read', 'section:member:read'], grantedScopes: ['section:event:read'] })
      .mockResolvedValueOnce({ health: 'healthy', latestCachedAt: null, requestedScopes: ['section:member:read'], grantedScopes: null })
      .mockRejectedValueOnce(new Error('Status request failed'));
    vi.spyOn(api, 'flushOsmCache').mockResolvedValue();
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/administration');
    await fixture.whenStable();
    fixture.detectChanges();
    const card = (fixture.nativeElement as HTMLElement).querySelector('section[aria-labelledby="osm-heading"]')!;
    expect(card.textContent).toContain('Unhealthy');
    expect(card.querySelector('app-status-indicator .px-status--error')).not.toBeNull();
    expect(card.querySelector('time')?.getAttribute('datetime')).toBe('2027-01-01T10:00:00Z');
    expect(card.textContent).toContain('Granted scopes:');
    expect(card.textContent).toContain('section:event:read');
    expect(card.textContent).toContain('section:member:read');
    Array.from(card.querySelectorAll('button')).find(button => button.textContent?.includes('Flush OSM cache'))!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(card.textContent).toContain('Healthy');
    expect(card.querySelector('app-status-indicator .px-status--success')).not.toBeNull();
    expect(card.textContent).toContain('No items cached.');
    expect(card.textContent).toContain('Unavailable for the current authorization.');
    Array.from(card.querySelectorAll('button')).find(button => button.textContent?.includes('Check status'))!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(card.querySelector('[role="alert"]')?.textContent).toContain('Status request failed');
    expect(card.querySelector('app-status-indicator .px-status--unknown')).not.toBeNull();
    expect(card.textContent).toContain('Most recently cached item:');
  });

  it('lets an administrator grant and remove the Scouting role', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'admin', email: 'admin@example.test', role: 'admin', hasScoutsRole: true
    });
    const account = {
      id: 'account-1', username: 'leader', email: 'leader@example.test', role: 'normal' as const,
      status: 'Active' as const, hasScoutsRole: false, hasScoutingRole: false
    };
    vi.spyOn(api, 'listAccounts').mockResolvedValue([account]);
    vi.spyOn(api, 'listServices').mockResolvedValue([]);
    const update = vi.spyOn(api, 'updateAccountScoutingRole')
      .mockImplementation(async (_id, enabled) => ({ ...account, hasScoutingRole: enabled }));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/administration');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const button = (label: string) => Array.from(root.querySelectorAll<HTMLButtonElement>('.admin-table button'))
      .find(item => item.textContent?.trim() === label)!;
    button('Grant Scouting').click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(update).toHaveBeenLastCalledWith('account-1', true);

    button('Remove Scouting').click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(update).toHaveBeenLastCalledWith('account-1', false);
    expect(button('Grant Scouting')).toBeTruthy();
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
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?app=other&service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.scouts-rail-link')).toBeNull();
    expect(root.querySelector('.scout-scores-rail-link')).not.toBeNull();
    expect(window.sessionStorage.getItem('programx.scoutingActivated')).toBeNull();
  });

  it('shows one randomly selected Markdown tip above files on the Scouts dashboard', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    const random = vi.spyOn(Math, 'random');
    const expected = [
      'You can use https://scouting.programx.co.uk to get here even quicker.',
      'You can always contact your Leaders and Trustees on WhatsApp or Parent Portal.',
      'If you need any help on using this, Parents Portal or Scouting, ask a Leader.',
      'Programme information is intended not to include personal information, but page visits are recorded and may contain personal data.'
    ];
    for (let index = 0; index < expected.length; index++) {
      random.mockReturnValue((index + 0.1) / expected.length);
      const fixture = TestBed.createComponent(ScoutsDashboardComponent);
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
      const column = (fixture.nativeElement as HTMLElement).querySelector('.scouts-files')!;
      const card = column.querySelector('.did-you-know')!;
      expect(column.firstElementChild).toBe(card);
      const grid = (fixture.nativeElement as HTMLElement).querySelector('.scouts-grid')!;
      expect(Array.from(grid.querySelectorAll('h2')).map(heading => heading.textContent?.trim()))
        .not.toEqual(expect.arrayContaining(['Activities', 'Recent posts', 'Files']));
      expect(grid.querySelector('[aria-label="Activities"]')).not.toBeNull();
      expect(grid.querySelector('[aria-label="Recent posts"]')).not.toBeNull();
      expect(grid.querySelector('[aria-label="Files"]')).not.toBeNull();
      expect(card.querySelector('h2')?.textContent).toContain('Did you know');
      expect(card.querySelector('svg[lucideLightbulb]')).not.toBeNull();
      expect(card.querySelector('.activity-description-markdown')?.textContent?.trim()).toBe(expected[index]);
      if (index === 0) {
        expect(card.querySelector('a')?.getAttribute('href')).toBe('https://scouting.programx.co.uk');
      }
      fixture.destroy();
    }
  });

  it('renders every upcoming meeting and event returned by the API', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    const activities = Array.from({ length: 101 }, (_, index) => ({
      id: `${index}`, type: index % 2 === 0 ? 'meeting' as const : 'event' as const,
      title: `Activity ${index}`, date: '2099-01-02', startTime: null, endTime: null, needsHelpers: null, badges: null, durationDays: null
    }));
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue(activities);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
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

  it('loads section files and reports download failures', async () => {
    vi.mocked(api.listScoutsFiles).mockResolvedValue([{ id: '42', name: 'Guide.pdf', sizeBytes: 2048 }]);
    vi.spyOn(api, 'getScoutsFile').mockRejectedValue(new Error('Unavailable'));
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    const button = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.file-row');
    expect(button?.textContent).toContain('Guide.pdf');
    expect(button?.textContent).toContain('2 KB');
    button?.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(api.getScoutsFile).toHaveBeenCalledWith('42');
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.scouts-errors')?.textContent).toContain('The file could not be downloaded');
    expect(root.querySelector('.scouts-errors .px-status--error svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('shows an empty files state when the manifest is empty', async () => {
    vi.mocked(api.listScoutsFiles).mockResolvedValue([]);
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('No files available');
  });

  it('downloads the selected section file using its original name', async () => {
    vi.mocked(api.listScoutsFiles).mockResolvedValue([{ id: '42', name: 'Guide.pdf', sizeBytes: 3 }]);
    vi.spyOn(api, 'getScoutsFile').mockResolvedValue(new Blob(['abc']));
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    const createUrl = vi.fn().mockReturnValue('blob:synthetic');
    const revokeUrl = vi.fn();
    const originalCreate = URL.createObjectURL;
    const originalRevoke = URL.revokeObjectURL;
    URL.createObjectURL = createUrl;
    URL.revokeObjectURL = revokeUrl;
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      expect(this.download).toBe('Guide.pdf');
      expect(this.href).toBe('blob:synthetic');
    });
    try {
      (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.file-row')?.click();
      await fixture.whenStable();
      expect(click).toHaveBeenCalledOnce();
      expect(revokeUrl).toHaveBeenCalledWith('blob:synthetic');
    } finally {
      URL.createObjectURL = originalCreate;
      URL.revokeObjectURL = originalRevoke;
    }
  });

  it('shows dashboard caveats and Parent Portal links when activities are unavailable', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockRejectedValue(new Error('Unavailable'));
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const footer = (fixture.nativeElement as HTMLElement).querySelector('.scouts-footer');
    const paragraphs = footer?.querySelectorAll('p');
    expect(paragraphs?.[0].textContent?.trim()).toBe('Displayed events are not Member-specific and may not be available to book. Please use Parent Portal for more accurate and detailed information.');
    expect(paragraphs?.[1].textContent?.trim()).toBe('No personal data is stored for provision of this data. Use Parent Portal for an experience specifically for a Member.');
    expect(footer?.querySelectorAll('a')).toHaveLength(2);
    for (const link of Array.from(footer?.querySelectorAll('a') ?? [])) {
      expect(link.getAttribute('href')).toBe('https://www.onlinescoutmanager.co.uk/login.php');
      expect(link.getAttribute('rel')).toContain('noreferrer');
    }
  });

  it('shows linked recent posts with source colours and publication dates', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({
      items: [
        { source: '1st Marown Scouts', title: 'Local post', published: '2026-01-03T12:00:00Z', url: 'https://example.test/local', dateKind: 'published' },
        { source: 'BBC News', title: 'BBC story', published: '2026-01-02T10:00:00Z', url: 'https://www.bbc.co.uk/news/articles/example', dateKind: 'published' },
        { source: 'British Scouting Overseas', title: 'Overseas news', published: '2026-01-01T10:00:00Z', url: 'https://www.britishscoutingoverseas.org.uk/news/example', dateKind: 'published' },
        { source: 'Scouts UK YouTube', title: 'Scout video', published: '2025-12-31T10:00:00Z', url: 'https://www.youtube.com/watch?v=example', dateKind: 'published' }
      ],
      unavailableSources: []
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const posts = (fixture.nativeElement as HTMLElement).querySelectorAll('.rss-post');
    expect(posts).toHaveLength(4);
    expect(posts[0].querySelector('.rss-source')).not.toBeNull();
    expect(posts[1].querySelector('.rss-source.bbc')?.textContent).toContain('BBC News');
    expect(posts[2].querySelector('.rss-source.overseas')?.textContent).toContain('British Scouting Overseas');
    expect(posts[2].querySelector('a')?.getAttribute('href')).toBe('https://www.britishscoutingoverseas.org.uk/news/example');
    expect(posts[3].querySelector('.rss-source.yt')?.textContent).toContain('Scouts UK YouTube');
    expect(posts[3].querySelector('a')?.getAttribute('href')).toBe('https://www.youtube.com/watch?v=example');
    expect(posts[1].querySelector('time')?.textContent).toContain('2 Jan 2026, 10:00');
    expect(posts[1].querySelector('a')?.getAttribute('href')).toBe('https://www.bbc.co.uk/news/articles/example');
    expect(posts[1].querySelector('a')?.getAttribute('rel')).toContain('noopener');
  });

  it('warns when recent post sources are unavailable', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: ['British Scouting Overseas'] });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('.scouts-errors')?.textContent)
      .toContain('British Scouting Overseas');
  });

  it('places dashboard errors at the bottom with red icons and preserves retry controls', async () => {
    vi.spyOn(api, 'listUpcomingScoutsActivities')
      .mockRejectedValueOnce(new ApiRequestError('Busy', 429, '60'))
      .mockRejectedValueOnce(new Error('OSM unavailable'))
      .mockResolvedValueOnce([]);
    vi.spyOn(api, 'listScoutsRss').mockRejectedValue(new Error('Feeds unavailable'));
    vi.mocked(api.listScoutsFiles).mockRejectedValueOnce(new Error('Files unavailable')).mockResolvedValueOnce([]);
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const page = root.querySelector('.scouts-page')!;
    const errors = page.querySelector('.scouts-errors')!;
    expect(page.lastElementChild).toBe(errors);
    expect(page.querySelector('.scouts-grid')?.textContent).not.toContain('unavailable');
    expect(errors.textContent).toContain('Rate limit reached: Try again after 60.');
    expect(errors.textContent).toContain('Posts unavailable: Feeds unavailable');
    expect(errors.textContent).toContain('Files unavailable.');
    expect(errors.querySelectorAll('.px-status--error svg[aria-hidden="true"]')).toHaveLength(3);
    const findError = (text: string) => Array.from(errors.querySelectorAll('.scouts-error'))
      .find(element => element.textContent?.includes(text));
    (findError('Rate limit reached')?.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(errors.textContent).toContain('Activities unavailable: OSM unavailable');
    (findError('Activities unavailable')?.querySelector('button') as HTMLButtonElement).click();
    (findError('Files unavailable')?.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(errors.textContent).not.toContain('Activities unavailable');
    expect(errors.textContent).not.toContain('Files unavailable');
    expect(page.querySelector('.scouts-grid')?.textContent).toContain('No upcoming activities');
    expect(page.querySelector('.scouts-grid')?.textContent).toContain('No files available');
  });

  it('shows activities before extras and fills each field independently', async () => {
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([{
      id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02',
      startTime: null, endTime: null, needsHelpers: null, badges: null, durationDays: null
    }]);
    let resolveDescription!: (value: Awaited<ReturnType<typeof api.getDashboardActivityExtra>>) => void;
    vi.mocked(api.getDashboardActivityExtra).mockImplementation(async (_type, _id, kind) => {
      if (kind === 'description') return new Promise(resolve => { resolveDescription = resolve; });
      return { description: null, enabled: kind === 'at-home', badges: [], hasFiles: kind === 'files', startTime: null, endTime: null };
    });
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    vi.mocked(api.listScoutsFiles).mockResolvedValue([]);
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();
    const card = (fixture.nativeElement as HTMLElement).querySelector('.activity-card')!;
    expect(card.textContent).toContain('Meeting');
    expect(card.querySelector('[aria-label="Loading tags"]')).not.toBeNull();
    expect(card.querySelector('.activity-at-home')).not.toBeNull();
    expect(card.querySelector('.activity-files')).not.toBeNull();
    resolveDescription({ description: '[Outdoors]', enabled: null, badges: null, hasFiles: null, startTime: '18:00', endTime: '19:00' });
    await new Promise(resolve => setTimeout(resolve, 0));
    await fixture.whenStable();
    fixture.detectChanges();
    expect(card.querySelector('[aria-label="Loading tags"]')).toBeNull();
    expect(card.querySelector('.activity-tags')?.textContent).toContain('Outdoors');
    expect(card.querySelector('.activity-at-home')).not.toBeNull();
    expect(card.querySelector('.activity-files')).not.toBeNull();
    expect(card.textContent).toContain('18:00 – 19:00');
  });

  it('loads all activity extras in one batch', async () => {
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([{
      id: '20', type: 'event', title: 'Event', date: '2099-01-02',
      startTime: null, endTime: null, needsHelpers: null, badges: null, durationDays: null
    }]);
    let resolveBatch!: () => void;
    vi.mocked(api.listDashboardActivityExtras).mockImplementation(() => new Promise(resolve => { resolveBatch = resolve; }));
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    vi.mocked(api.listScoutsFiles).mockResolvedValue([]);
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await new Promise(resolve => setTimeout(resolve, 0));
    expect(api.listDashboardActivityExtras).toHaveBeenCalledTimes(1);
    expect(api.getDashboardActivityExtra).not.toHaveBeenCalled();
    fixture.destroy();
    resolveBatch();
  });

  it('marks omitted batch items as retryable errors', async () => {
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([{
      id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02',
      startTime: null, endTime: null, needsHelpers: null, badges: null, durationDays: null
    }]);
    vi.mocked(api.listDashboardActivityExtras).mockResolvedValue();
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    vi.mocked(api.listScoutsFiles).mockResolvedValue([]);
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    const card = (fixture.nativeElement as HTMLElement).querySelector('.activity-card')!;
    expect(card.textContent).toContain('Tags unavailable');
    expect(card.textContent).toContain('Files unavailable');
    expect(card.textContent).toContain('At-home availability unavailable');
    expect(card.querySelectorAll('.activity-error button')).toHaveLength(3);
  });

  it('keeps activity failures on their card and other warnings at the bottom', async () => {
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([{
      id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02',
      startTime: null, endTime: null, needsHelpers: null, badges: null, durationDays: null
    }]);
    vi.mocked(api.getDashboardActivityExtra).mockImplementation(async (_type, _id, kind) => {
      if (kind === 'files' || kind === 'at-home') throw new ApiRequestError('Unavailable', 503, undefined, 'reference-123');
      return { description: null, enabled: false, badges: [], hasFiles: false, startTime: null, endTime: null };
    });
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: ['BBC News'] });
    vi.mocked(api.listScoutsFiles).mockResolvedValue([]);
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const errors = root.querySelector('.scouts-errors')!;
    expect(root.querySelector('.activity-card')?.textContent).toContain('Meeting');
    expect(root.querySelector('.activity-card')?.textContent).toContain('Files unavailable');
    expect(root.querySelector('.activity-card')?.textContent).toContain('At-home availability unavailable');
    expect(root.querySelector('.activity-card')?.textContent).toContain('reference-123');
    expect(errors.textContent).toContain('BBC News');
    expect(errors.querySelectorAll('.px-status--error')).toHaveLength(1);
  });

  it('reports unavailable tags and retries without hiding activities', async () => {
    const activity = {
      id: '10', type: 'meeting' as const, title: 'Meeting', date: '2099-01-02',
      startTime: null, endTime: null, needsHelpers: null, badges: null, durationDays: null
    };
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([activity]);
    let failed = false;
    vi.mocked(api.getDashboardActivityExtra).mockImplementation(async (_type, _id, kind) => {
      if (kind === 'description' && !failed) { failed = true; throw new ApiRequestError('Unavailable', 502, undefined, 'tag-ref'); }
      return { description: kind === 'description' ? '[Outdoors]' : null, enabled: false, badges: [], hasFiles: false, startTime: null, endTime: null };
    });
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    vi.mocked(api.listScoutsFiles).mockResolvedValue([]);
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.activity-card')?.textContent).toContain('Meeting');
    expect(root.querySelector('.activity-tags')).toBeNull();
    expect(root.querySelector('.activity-error')?.textContent).toContain('Tags unavailable.');
    expect(root.querySelector('.activity-error')?.textContent).toContain('tag-ref');
    (root.querySelector('.activity-error button') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.activity-tags')?.textContent).toContain('Outdoors');
    expect(root.querySelector('.activity-error')).toBeNull();
  });

  it('shows activity cards and their live details', async () => {
    vi.mocked(api.listScoutScoreTerms).mockResolvedValue([
      { id: '1', name: 'Future term', startDate: '2098-12-29', endDate: '2099-01-12', isCurrent: false }
    ]);
    vi.mocked(api.getDashboardActivityExtra).mockImplementation(async (_type, id, kind) => ({
      description: kind === 'description' ? (id === '10' ? '<p>[Outdoor fun] [ CAMP ] [camp] [More info](https://example.org/[section])</p>' : '[camp]') : null,
      enabled: true, hasFiles: id === '10', startTime: null, endTime: null,
      badges: id === '20' ? [{ name: 'Orienteer', imageUrl: 'https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_2.png' }] : []
    }));
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([
      { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', startTime: '18:30', endTime: '20:00', needsHelpers: true,
        badges: [{ name: 'Teamwork', imageUrl: 'https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_1.png' }], durationDays: null,
        description: '<p>[Outdoor fun] [ CAMP ] [camp] [More info](https://example.org/[section])</p>' },
      { id: '20', type: 'event', title: 'Event', date: '2099-01-01', startTime: null, endTime: null, needsHelpers: null,
        badges: [{ name: 'Orienteer', imageUrl: 'https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_2.png' }], durationDays: 4,
        description: '[camp]' }
    ]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    const getDetail = vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', startTime: '18:30', endTime: '20:00', needsHelpers: true,
        badges: [{ name: 'Teamwork', imageUrl: 'https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_1.png' }], durationDays: null },
      description: '<p>Bring a coat.</p><p>Meet at 6.<br>Be ready.</p><p>[Outdoor fun] [ CAMP ] [camp] [More info](https://example.org/[section]) [Details](https://example.org/a(b)) [Unsafe](javascript:alert(1)) ![Remote](https://invalid.example/photo.png)</p><script>unsafe()</script><img src="https://invalid.example/tracker">',
      kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const cards = (fixture.nativeElement as HTMLElement).querySelectorAll('.activity-card');
    expect(cards).toHaveLength(2);
    expect(cards[0].querySelector('.activity-type')?.textContent?.trim()).toBe('meeting');
    expect(cards[1].querySelector('.activity-type.event')).not.toBeNull();
    expect(cards[0].querySelector('.activity-weekday')?.textContent).toBe('FRI');
    expect(cards[0].querySelector('.activity-date strong')?.textContent).toBe('02');
    expect(cards[0].querySelector('.activity-month')?.textContent).toBe('Jan');
    expect(cards[0].textContent).toContain('18:30 – 20:00');
    const badge = cards[0].querySelector('.activity-badges img');
    expect(badge?.getAttribute('alt')).toBe('Teamwork');
    expect(badge?.getAttribute('src')).toBe('https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_1.png');
    expect(cards[0].querySelector('.activity-badges')?.previousElementSibling?.tagName).toBe('P');
    expect(cards[1].querySelector('.activity-badges img')?.getAttribute('alt')).toBe('Orienteer');
    expect(cards[1].querySelector('.activity-duration')?.textContent?.trim()).toBe('4 days');
    expect(cards[1].querySelector('.activity-duration')?.previousElementSibling?.classList.contains('activity-date')).toBe(true);
    expect(cards[0].querySelector('.activity-duration')).toBeNull();
    expect(cards[0].querySelectorAll('.activity-tags span')).toHaveLength(2);
    const tags = cards[0].querySelectorAll<HTMLElement>('.activity-tags span');
    expect(Array.from(tags, tag => tag.textContent?.trim())).toEqual(['Outdoor fun', 'CAMP']);
    expect(tags[1].style.color).toBe((cards[1].querySelector('.activity-tags span') as HTMLElement).style.color);
    expect(tags[0].style.color).not.toBe('');
    expect(cards[0].querySelector('.activity-files')?.textContent).toContain('Downloadable files');
    expect(cards[0].querySelector('.activity-indicators')?.previousElementSibling?.classList.contains('activity-tags')).toBe(true);
    expect(cards[0].querySelector('.activity-at-home')?.textContent).toContain('Participate at home');
    expect(cards[0].querySelector('.activity-at-home')?.previousElementSibling?.classList.contains('activity-files')).toBe(true);
    expect(cards[1].querySelector('.activity-files')).toBeNull();
    expect(cards[1].querySelector('.activity-at-home')?.textContent).toContain('Participate at home');
    expect(cards[0].querySelector('.activity-help')?.textContent).toContain('HELP US RUN THIS SESSION');
    expect(cards[0].querySelector('.activity-help span')?.textContent).toBe('SHOW YOU CAN SUPPORT OUR MEMBERS IN PARENT PORTAL');
    expect(cards[1].querySelector('.activity-help')).toBeNull();
    expect(cards[1].textContent).toContain('Time to be confirmed');
    expect(cards[0].querySelector('.activity-details')?.getAttribute('href')).toBe('/scouts/upcoming/meeting/10');
    const meetingHeading = cards[0].querySelector<HTMLAnchorElement>('h3 a');
    expect(meetingHeading?.textContent).toBe('Meeting');
    expect(meetingHeading?.getAttribute('href')).toBe('/scouts/upcoming/meeting/10');
    expect(cards[1].querySelector('h3 a')?.getAttribute('href')).toBe('/scouts/upcoming/event/20');
    meetingHeading!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    const detail = fixture.nativeElement as HTMLElement;
    expect(getDetail).toHaveBeenCalledWith('meeting', '10');
    expect(detail.querySelector('.activity-copy h1')?.textContent).toBe('Meeting');
    expect(detail.querySelector('app-term-roadmap h2')?.textContent).toBe('Future term');
    expect(detail.querySelector('.detail-main > app-term-roadmap')).not.toBeNull();
    expect(detail.querySelector('.detail-main')?.lastElementChild?.tagName).toBe('APP-TERM-ROADMAP');
    expect(detail.querySelector('.activity-copy h1 a')).toBeNull();
    expect(detail.querySelector('.activity-description')?.textContent).toContain('Bring a coat.');
    expect(detail.querySelector('.activity-description')?.textContent).toContain('Meet at 6.');
    expect(detail.querySelector('.activity-description')?.textContent).toContain('Be ready.');
    expect(detail.querySelector('.activity-description')?.textContent).not.toContain('unsafe()');
    expect(detail.querySelector('.activity-description')?.textContent).not.toContain('[Outdoor fun]');
    const links = detail.querySelectorAll<HTMLAnchorElement>('.activity-description a');
    expect(links[0].textContent).toBe('More info');
    expect(links[0].getAttribute('href')).toBe('https://example.org/%5Bsection%5D');
    expect(links[1].getAttribute('href')).toBe('https://example.org/a(b)');
    expect(links[0].getAttribute('target')).toBeNull();
    expect(links[2].getAttribute('href')).not.toMatch(/^javascript:/i);
    expect(detail.querySelectorAll('.activity-tags span')).toHaveLength(2);
    expect((detail.querySelector('.activity-tags span') as HTMLElement).style.color).toBe(tags[0].style.color);
    expect(detail.querySelector('.activity-description img')).toBeNull();
    expect(detail.querySelector('.activity-help')).not.toBeNull();
    expect(detail.querySelector('.kit-card')).toBeNull();
    expect(detail.querySelector('.booking-card')).toBeNull();
    expect(detail.querySelector('.share-card h2')?.textContent).toBe('Share');
    expect(detail.querySelector('.back-link')?.getAttribute('href')).toBe('/?service=1stmarown-scouts');
    const portal = detail.querySelector('.detail-heading a.btn');
    expect(portal?.textContent).toContain('Parent Portal');
    expect(portal?.getAttribute('href')).toBe('https://www.onlinescoutmanager.co.uk/login.php');
    expect(portal?.getAttribute('target')).toBe('_blank');
    expect(portal?.getAttribute('rel')).toContain('noreferrer');
  });

  it.each([
    { identity: null, button: 'Sign in' },
    { identity: { username: 'member', email: 'member@example.test', role: 'normal' as const, hasScoutsRole: false, roles: ['normal'] }, button: 'Sign in with a Leader account' },
    { identity: { username: 'leader', email: 'leader@example.test', role: 'normal' as const, hasScoutsRole: true, roles: ['scouting'] }, button: null }
  ])('shows the Leader sign-in card only when appropriate: $button', async ({ identity, button }) => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(identity);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const card = root.querySelector('.detail-side .leader-card');
    if (button === null) {
      expect(card).toBeNull();
      expect(root.querySelector('.detail-actions button')?.textContent?.trim()).toBe('Print');
      expect(api.getMeetingSchedule).toHaveBeenCalledWith('10');
    } else {
      expect(card?.textContent).toContain('printing, scores management and request tracking');
      expect(card?.previousElementSibling?.classList.contains('helper-card')).toBe(true);
      expect(card?.querySelector('a')?.textContent?.trim()).toBe(button);
      expect(card?.querySelector('a')?.getAttribute('href')).toBe('/signin');
      expect(root.querySelector('.detail-actions button')).toBeNull();
      expect(api.getMeetingSchedule).not.toHaveBeenCalled();
      expect(root.querySelector('.meeting-activity-card')).toBeNull();
      expect(root.querySelector('.staffing-card')).toBeNull();
    }
    fixture.destroy();
  });

  it('keeps schedule notes visible and retries unavailable meeting activities', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'leader', email: 'leader@example.test', role: 'normal', hasScoutsRole: true, roles: ['scouting']
    });
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    });
    const notes = { preparation: 'Prepare', startOfMeeting: null, games: null, activity: null, endOfMeeting: null, staffing: null };
    vi.mocked(api.getMeetingSchedule).mockResolvedValueOnce({ ...notes, activities: null }).mockResolvedValueOnce({
      ...notes, activities: [{ id: '201', title: 'Activity', description: null, resources: null, instructions: null }]
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.schedule-card')?.textContent).toContain('Prepare');
    expect(root.querySelector('.meeting-activity-card [role="alert"]')?.textContent).toContain('unavailable');
    root.querySelector<HTMLButtonElement>('.meeting-activity-card button')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.meeting-activity-card h2')?.textContent).toBe('Activity');
    fixture.destroy();
  });

  it('distinguishes an unavailable leader lookup from an unassigned leader', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'leader', email: 'leader@example.test', role: 'normal', hasScoutsRole: true, roles: ['scouting']
    });
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    });
    const schedule = { preparation: null, startOfMeeting: null, games: null, activity: null, endOfMeeting: null, activities: [] };
    const staffing = { leaderName: null, leaderNotes: 'Leader note', adultsRequired: 0, adultNotes: null };
    vi.mocked(api.getMeetingSchedule)
      .mockResolvedValueOnce({ ...schedule, staffing: { ...staffing, leaderNameAvailable: false } })
      .mockResolvedValueOnce({ ...schedule, staffing: { ...staffing, leaderNameAvailable: true } });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.staffing-card')?.textContent).toContain('Unavailable');
    expect(root.querySelector('.staffing-card')?.textContent).toContain('Leader note');
    root.querySelector<HTMLButtonElement>('.staffing-card button')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.staffing-card')?.textContent).toContain('Not assigned');
    expect(root.querySelector('.staffing-card button')).toBeNull();
    fixture.destroy();
  });

  it('shows all Leader meeting schedule notes as Markdown and retries failures', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'leader', email: 'leader@example.test', role: 'normal', hasScoutsRole: true, roles: ['scouting']
    });
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    });
    vi.mocked(api.getMeetingSchedule).mockRejectedValueOnce(new Error('Unavailable')).mockResolvedValue({
      preparation: '**Prepare**\n\n<https://example.org> and `<script>`', startOfMeeting: 'Welcome', games: '- Game one\n- Game two',
      activity: null, endOfMeeting: 'Finish<script>unsafe()</script>',
      activities: [
        { id: '201', title: 'First activity', description: '**Make** a shelter', resources: '- Rope', instructions: '*Build* it' },
        { id: '202', title: 'Second activity', description: null, resources: null, instructions: 'Finish' }
      ],
      staffing: { leaderName: 'Alex Example', leaderNameAvailable: true, leaderNotes: '**Lead**', adultsRequired: 2, adultNotes: '*Assist*' }
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.schedule-card [role="alert"]')?.textContent).toContain('unavailable');
    root.querySelector<HTMLButtonElement>('.schedule-card button')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    const card = root.querySelector('.schedule-card')!;
    expect(Array.from(card.querySelectorAll('h3')).map(heading => heading.textContent?.trim()))
      .toEqual(['Preparation', 'Start of meeting', 'Games', 'Activity', 'End of meeting']);
    expect(card.querySelector('strong')?.textContent).toBe('Prepare');
    expect(card.querySelector('a')?.getAttribute('href')).toBe('https://example.org');
    expect(card.querySelector('code')?.textContent).toBe('<script>');
    expect(card.querySelector('script')).toBeNull();
    expect(card.querySelectorAll('li')).toHaveLength(2);
    expect(card.textContent).toContain('Not provided.');
    expect(card.textContent).not.toContain('unsafe()');
    const activities = root.querySelectorAll('.meeting-activity-card');
    expect(activities).toHaveLength(2);
    expect(activities[0].querySelector('h2')?.textContent).toBe('First activity');
    expect(activities[0].querySelector('strong')?.textContent).toBe('Make');
    expect(activities[0].querySelector('li')?.textContent).toBe('Rope');
    expect(activities[0].querySelector('em')?.textContent).toBe('Build');
    expect(activities[1].querySelector('h2')?.textContent).toBe('Second activity');
    const staffing = root.querySelector('.detail-side .staffing-card')!;
    expect(staffing.textContent).toContain('Alex Example');
    expect(staffing.textContent).toContain('Additional adults required');
    expect(staffing.textContent).toContain('2');
    expect(staffing.querySelector('strong')?.textContent).toBe('Lead');
    expect(staffing.querySelector('em')?.textContent).toBe('Assist');
    fixture.destroy();
  });

  it('does not request a schedule for an event, even for Leaders', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'leader', email: 'leader@example.test', role: 'normal', hasScoutsRole: true, roles: ['scouting']
    });
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '20', type: 'event', title: 'Event', date: '2099-01-02', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/event/20');
    await fixture.whenStable();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('.schedule-card')).toBeNull();
    expect((fixture.nativeElement as HTMLElement).querySelector('.staffing-card')).toBeNull();
    expect(api.getMeetingSchedule).not.toHaveBeenCalled();
    fixture.destroy();
  });

  it('does not print an incomplete schedule or show notes from a previous meeting', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'leader', email: 'leader@example.test', role: 'normal', hasScoutsRole: true, roles: ['scouting']
    });
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockImplementation(async (_type, id) => ({
      activity: { id, type: 'meeting', title: `Meeting ${id}`, date: '2099-01-02', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    }));
    let resolveOld!: (schedule: Awaited<ReturnType<typeof api.getMeetingSchedule>>) => void;
    vi.mocked(api.getMeetingSchedule).mockImplementation(id => id === '10'
      ? new Promise(resolve => { resolveOld = resolve; })
      : Promise.resolve({ preparation: 'New meeting notes', startOfMeeting: null, games: null, activity: null, endOfMeeting: null, activities: [], staffing: null }));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10');
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector<HTMLButtonElement>('.detail-actions button')?.disabled).toBe(true);

    await router.navigateByUrl('/scouts/upcoming/meeting/11');
    await new Promise(resolve => setTimeout(resolve, 0));
    resolveOld({ preparation: 'Old meeting notes', startOfMeeting: null, games: null, activity: null, endOfMeeting: null, activities: [], staffing: null });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.schedule-card')?.textContent).toContain('New meeting notes');
    expect(root.querySelector('.schedule-card')?.textContent).not.toContain('Old meeting notes');
    expect(root.querySelector<HTMLButtonElement>('.detail-actions button')?.disabled).toBe(false);
    fixture.destroy();
  });

  it('prints the activity and full at-home details for Leaders', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue({
      username: 'leader', email: 'leader@example.test', role: 'normal', hasScoutsRole: true, roles: ['scouting']
    });
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', startTime: '18:30',
        endTime: '20:00', needsHelpers: null, badges: null, durationDays: null, atHomeEnabled: true },
      description: '**Meeting details**', kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false,
      bookingSettings: null, atHome: { introduction: '**Welcome home**', activities: [
        { id: '201', title: 'Build a shelter', description: '**Shelter description**',
          resources: '- Rope\n- Tarpaulin', instructions: '1. Build\n2. Check<script>unsafe()</script>' }
      ] }
    });
    const print = vi.spyOn(window, 'print').mockImplementation(() => undefined);
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const printButton = root.querySelector<HTMLButtonElement>('.detail-actions button')!;
    expect(printButton.nextElementSibling?.textContent).toContain('Parent Portal');
    printButton.click();
    expect(print).toHaveBeenCalledOnce();
    expect(root.querySelector('.activity-description strong')?.textContent).toBe('Meeting details');
    expect(root.querySelector('.at-home-introduction strong')?.textContent).toBe('Welcome home');
    const printableHome = root.querySelector('.print-at-home')!;
    expect(printableHome.querySelector('h3')?.textContent).toBe('Build a shelter');
    expect(printableHome.querySelector('strong')?.textContent).toBe('Shelter description');
    expect(printableHome.querySelectorAll('ul li')).toHaveLength(2);
    expect(printableHome.querySelectorAll('ol li')).toHaveLength(2);
    expect(printableHome.textContent).not.toContain('unsafe()');
    fixture.destroy();
  });

  it('reports and retries an unavailable Leader access check', async () => {
    const getUser = vi.spyOn(api, 'getCurrentUser').mockRejectedValue(new Error('Unavailable'));
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.leader-card')?.textContent).toContain('Leader access could not be checked');
    getUser.mockResolvedValue(null);
    root.querySelector<HTMLButtonElement>('.leader-card button')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.leader-card a')?.getAttribute('href')).toBe('/signin');
    fixture.destroy();
  });

  it('shows selected at-home activities and opens their ProgramX detail page', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', startTime: '18:30',
        endTime: '20:00', needsHelpers: null, badges: null, durationDays: null, atHomeEnabled: true },
      description: 'Meeting notes', kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false,
      bookingSettings: null, atHome: { introduction: '**Take part at home.**<script>unsafe()</script>',
        activities: [{ id: '201', title: 'Build a shelter', description: '**Description**',
          resources: '- Rope\n- Tarpaulin', instructions: '1. Build\n2. Check<script>unsafe()</script>' }] }
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const card = root.querySelector('.detail-main .at-home-card');
    expect(card?.querySelector('h2')?.textContent).toBe('Participate at Home');
    expect(card?.querySelector('.at-home-introduction strong')?.textContent).toBe('Take part at home.');
    expect(card?.textContent).toContain('Take part at home.');
    expect(card?.textContent).not.toContain('unsafe()');
    const link = card?.querySelector<HTMLAnchorElement>('a');
    expect(link?.getAttribute('href')).toBe('/scouts/upcoming/meeting/10/at-home/201?service=1stmarown-scouts');
    link!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('app-at-home-activity h1')?.textContent).toBe('Build a shelter');
    const atHomePage = root.querySelector('app-at-home-activity') as HTMLElement;
    expect(atHomePage.querySelector('section strong')?.textContent).toBe('Description');
    expect(atHomePage.querySelectorAll('section ul li')).toHaveLength(2);
    expect(atHomePage.querySelectorAll('section ol li')).toHaveLength(2);
    expect(atHomePage.textContent).not.toContain('unsafe()');

    await router.navigateByUrl('/scouts/upcoming/meeting/10/at-home/999?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('app-at-home-activity [role="alert"]')?.textContent)
      .toContain('not available for participation at home');
    expect(root.querySelector('app-at-home-activity')?.textContent).not.toContain('Build a shelter');
  });

  it('keeps the meeting visible when its at-home content is unavailable', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null, atHomeEnabled: true },
      description: 'Meeting notes', kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false,
      bookingSettings: null, atHome: null, atHomeUnavailable: true
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.activity-copy h1')?.textContent).toBe('Meeting');
    expect(root.querySelector('.at-home-card [role="alert"]')?.textContent).toContain('unavailable');
  });

  it('keeps activities visible and retries when file availability fails', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([
      { id: '20', type: 'event', title: 'Event', date: '2099-01-01', startTime: null, endTime: null,
        needsHelpers: null, badges: null, durationDays: null }
    ]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    let failed = false;
    vi.mocked(api.getDashboardActivityExtra).mockImplementation(async (_type, _id, kind) => {
      if (kind === 'files' && !failed) { failed = true; throw new ApiRequestError('Unavailable', 502, undefined, 'file-ref'); }
      return { description: null, enabled: false, badges: [], hasFiles: kind === 'files', startTime: null, endTime: null };
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.activity-card')).not.toBeNull();
    expect(root.querySelector('.activity-files')).toBeNull();
    const warning = Array.from(root.querySelectorAll('.activity-error'))
      .find(element => element.textContent?.includes('Files unavailable'));
    expect(warning?.textContent).toContain('file-ref');
    warning?.querySelector<HTMLButtonElement>('button')?.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.activity-files')?.textContent).toContain('Downloadable files');
  });

  it('shows at-home availability only when enabled and reports unknown status', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([
      { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-01', startTime: null, endTime: null,
        needsHelpers: null, badges: null, durationDays: null },
      { id: '20', type: 'event', title: 'Event', date: '2099-01-02', startTime: null, endTime: null,
        needsHelpers: null, badges: null, durationDays: null }
    ]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    let failed = false;
    vi.mocked(api.getDashboardActivityExtra).mockImplementation(async (_type, id, kind) => {
      if (kind === 'at-home' && id === '20' && !failed) { failed = true; throw new ApiRequestError('Unavailable', 502, undefined, 'home-ref'); }
      return { description: null, enabled: id === '20', badges: [], hasFiles: false, startTime: null, endTime: null };
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.activity-at-home')).toBeNull();
    const warning = Array.from(root.querySelectorAll('.activity-error'))
      .find(element => element.textContent?.includes('At-home availability'));
    expect(warning).toBeDefined();
    warning?.querySelector<HTMLButtonElement>('button')?.click();
    await fixture.whenStable();
    fixture.detectChanges();
    const cards = root.querySelectorAll('.activity-card');
    expect(cards[0].querySelector('.activity-at-home')).toBeNull();
    expect(cards[1].querySelector('.activity-at-home')?.textContent).toContain('Participate at home');
  });

  it('shows a retryable error for unavailable upcoming activity details', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    const getDetail = vi.spyOn(api, 'getUpcomingScoutsActivity').mockRejectedValueOnce(new Error('Details unavailable'))
      .mockResolvedValueOnce({
        activity: { id: '20', type: 'event', title: 'Event', date: '2099-01-01', startTime: null,
          endTime: null, needsHelpers: false, badges: null, durationDays: 2 },
        description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
      });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/event/20');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('[role="alert"]')?.textContent).toContain('Details unavailable');
    expect(root.querySelector('.detail-heading a.btn')?.textContent).toContain('Parent Portal');
    root.querySelector<HTMLButtonElement>('.detail-error button')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(getDetail).toHaveBeenCalledTimes(2);
    expect(root.querySelector('.activity-type.event')).not.toBeNull();
    expect(root.querySelector('.activity-description')?.textContent).toContain('No description available');
    expect(root.querySelector('.kit-card')).toBeNull();
  });

  it('keeps activity details visible when files fail, retries, and downloads the selected file', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '20', type: 'event', title: 'Camp', date: '2099-01-01', startTime: null,
        endTime: null, needsHelpers: null, atHomeEnabled: true,
        badges: [{ name: 'Orienteer', imageUrl: 'https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_2.png' }], durationDays: 2 },
      description: 'Camp details', kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    });
    vi.mocked(api.listUpcomingScoutsFiles).mockRejectedValueOnce(new Error('Unavailable'))
      .mockResolvedValueOnce([{ id: '42', name: 'Guide.pdf', sizeBytes: 3 }]);
    const download = vi.spyOn(api, 'getUpcomingScoutsFile').mockRejectedValueOnce(new Error('Unavailable'))
      .mockResolvedValueOnce(new Blob(['abc']));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/event/20');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.activity-description')?.textContent).toContain('Camp details');
    expect(root.querySelector('.activity-badges img')?.getAttribute('alt')).toBe('Orienteer');
    expect(root.querySelector('.activity-at-home')?.textContent).toContain('Participate at home');
    expect(root.querySelector('.activity-files')).toBeNull();
    expect(root.querySelector('.files-card [role="alert"]')?.textContent).toContain('Files are unavailable');
    root.querySelector<HTMLButtonElement>('.files-card button')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(api.listUpcomingScoutsFiles).toHaveBeenLastCalledWith('event', '20');
    expect(root.querySelector('.file-download')?.textContent).toContain('Guide.pdf');
    expect(root.querySelector('.activity-files')?.textContent).toContain('Downloadable files');
    expect(root.querySelector('.detail-side .files-card')).not.toBeNull();
    expect(root.querySelector('.detail-main .files-card')).toBeNull();
    expect(root.querySelector('.file-download svg[aria-hidden="true"]')).not.toBeNull();
    root.querySelector<HTMLButtonElement>('.file-download')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('.files-card [role="alert"]')?.textContent).toContain('could not be downloaded');
    const originalCreate = URL.createObjectURL;
    const originalRevoke = URL.revokeObjectURL;
    URL.createObjectURL = vi.fn().mockReturnValue('blob:synthetic');
    URL.revokeObjectURL = vi.fn();
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      expect(this.download).toBe('Guide.pdf');
    });
    try {
      root.querySelector<HTMLButtonElement>('.file-download')!.click();
      await fixture.whenStable();
      expect(download).toHaveBeenLastCalledWith('event', '20', '42');
      expect(click).toHaveBeenCalledOnce();
      expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:synthetic');
    } finally {
      URL.createObjectURL = originalCreate;
      URL.revokeObjectURL = originalRevoke;
    }
  });

  it('hides the files card when an activity has no files', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-01', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(api.listUpcomingScoutsFiles).toHaveBeenCalledWith('meeting', '10');
    expect((fixture.nativeElement as HTMLElement).querySelector('.files-card')).toBeNull();
  });

  it('ignores a file list that finishes after navigation to another activity', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockImplementation(async (type, id) => ({
      activity: { id, type, title: id === '10' ? 'Meeting' : 'Event', date: '2099-01-01', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    }));
    let finishMeeting!: (files: { id: string; name: string; sizeBytes: number }[]) => void;
    vi.mocked(api.listUpcomingScoutsFiles).mockImplementation((type) =>
      type === 'meeting'
        ? new Promise((resolve) => { finishMeeting = resolve; })
        : Promise.resolve([{ id: '43', name: 'Event.pdf', sizeBytes: 2 }]));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/meeting/10');
    await fixture.whenStable();
    await router.navigateByUrl('/scouts/upcoming/event/20');
    await fixture.whenStable();
    finishMeeting([{ id: '42', name: 'Meeting.pdf', sizeBytes: 3 }]);
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.files-card')?.textContent).toContain('Event.pdf');
    expect(root.querySelector('.files-card')?.textContent).not.toContain('Meeting.pdf');

    let finishDownload!: (blob: Blob) => void;
    vi.spyOn(api, 'getUpcomingScoutsFile').mockImplementation(() =>
      new Promise((resolve) => { finishDownload = resolve; }));
    const originalCreate = URL.createObjectURL;
    URL.createObjectURL = vi.fn().mockReturnValue('blob:synthetic');
    try {
      root.querySelector<HTMLButtonElement>('.file-download')!.click();
      await router.navigateByUrl('/scouts/upcoming/meeting/10');
      await fixture.whenStable();
      finishDownload(new Blob(['ab']));
      await fixture.whenStable();
      expect(URL.createObjectURL).not.toHaveBeenCalled();
    } finally {
      URL.createObjectURL = originalCreate;
    }
  });

  it('shows an event kit list grouped by heading with quantities and instructions', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockResolvedValue({
      activity: { id: '20', type: 'event', title: 'Camp', date: '2099-01-01', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: 2 },
      description: 'Camp details', maximumAttendees: 16, attendanceLimitUnavailable: false,
      bookingSettings: { confirmationDeadline: '2098-12-20', confirmationDeadlineAvailable: true, allowChanges: true },
      kitList: {
        name: 'Camp kit', instructions: 'Label everything.\nWear sturdy shoes.',
        items: [
          { heading: 'Clothing', name: 'Coat', description: 'Warm', quantity: 2 },
          { heading: 'Clothing', name: 'Hat', description: null, quantity: 1 },
          { heading: 'Equipment', name: 'Torch', description: '<script>unsafe</script>', quantity: 1 }
        ]
      }
    });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/event/20');
    await fixture.whenStable();
    fixture.detectChanges();
    const kit = (fixture.nativeElement as HTMLElement).querySelector('.kit-card')!;
    expect(kit.nextElementSibling?.tagName).toBe('APP-TERM-ROADMAP');
    expect(kit.querySelector('h2')?.textContent).toBe('Kit list');
    expect(kit.querySelector('.kit-name')?.textContent).toBe('Camp kit');
    expect(kit.querySelector('.kit-instructions')?.textContent).toContain('Label everything.\nWear sturdy shoes.');
    expect(Array.from(kit.querySelectorAll('h3'), heading => heading.textContent)).toEqual(['Clothing', 'Equipment']);
    expect(kit.querySelectorAll('li')).toHaveLength(3);
    expect(kit.querySelector('li')?.textContent).toContain('Coat (2)');
    expect(kit.querySelector('script')).toBeNull();
    const description = (fixture.nativeElement as HTMLElement).querySelector('.activity-description')!;
    expect(description.textContent).toContain('Camp details');
    expect(description.querySelector('strong')?.textContent).toBe('Maximum attendees: 16');
    const booking = (fixture.nativeElement as HTMLElement).querySelector('.booking-card')!;
    expect(booking.querySelector('h2')?.textContent).toBe('How to book');
    expect(booking.querySelector('p')?.textContent).toBe('Let us know your Scout will be attending in Parent Portal.');
    expect(booking.querySelector('p')?.nextElementSibling?.tagName).toBe('DL');
    expect(booking.querySelector('time')?.textContent).toBe('20 December 2098');
    expect(booking.textContent).toContain('Changes before deadline');
    expect(booking.textContent).toContain('Allowed');
    expect(booking.parentElement?.querySelector('.share-card')).not.toBeNull();
  });

  it('shows absent and unavailable event booking settings without guessing', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockImplementation(async (type, id) => ({
      activity: { id, type, title: 'Event', date: '2099-01-01', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false,
      bookingSettings: id === '20' ? { confirmationDeadline: null, confirmationDeadlineAvailable: true, allowChanges: false }
        : id === '21' ? { confirmationDeadline: null, confirmationDeadlineAvailable: false, allowChanges: null } : null
    }));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    for (const id of ['20', '21', '22']) {
      await router.navigateByUrl(`/scouts/upcoming/event/${id}`);
      await fixture.whenStable();
      fixture.detectChanges();
      const card = (fixture.nativeElement as HTMLElement).querySelector('.booking-card')!;
      if (id === '20') {
        expect(card.textContent).toContain('No deadline set');
        expect(card.textContent).toContain('Not allowed');
      } else if (id === '21') {
        expect(card.querySelectorAll('dd')).toHaveLength(2);
        expect(Array.from(card.querySelectorAll('dd'), value => value.textContent?.trim())).toEqual(['Unavailable', 'Unavailable']);
      } else {
        expect(card.textContent).toContain('Booking settings are unavailable');
      }
    }
  });

  it('distinguishes no limit, zero places and unavailable limit information', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockImplementation(async (type, id) => ({
      activity: { id, type, title: 'Camp', date: '2099-01-01', startTime: null,
        endTime: null, needsHelpers: null, badges: null, durationDays: null },
      description: 'Details', kitList: null, maximumAttendees: id === '21' ? 0 : null,
      attendanceLimitUnavailable: id === '22', bookingSettings: null
    }));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    for (const id of ['20', '21', '22']) {
      await router.navigateByUrl(`/scouts/upcoming/event/${id}`);
      await fixture.whenStable();
      fixture.detectChanges();
      const notice = (fixture.nativeElement as HTMLElement).querySelector('.attendance-limit');
      if (id === '20') expect(notice).toBeNull();
      if (id === '21') expect(notice?.querySelector('strong')?.textContent).toBe('Maximum attendees: 0');
      if (id === '22') expect(notice?.textContent).toContain('Attendance limit information is unavailable');
    }
  });

  it('shares a clean activity link and generates a scannable QR code', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockImplementation(async (type, id) => ({
      activity: { id, type, title: 'Camp', date: '2099-01-01', startTime: type === 'meeting' ? '18:30' : null,
        endTime: type === 'meeting' ? '20:00' : null, needsHelpers: null, badges: null, durationDays: null },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    }));
    const clipboard = Object.getOwnPropertyDescriptor(navigator, 'clipboard');
    const writeText = vi.fn().mockResolvedValueOnce(undefined).mockRejectedValueOnce(new Error('Denied'));
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText } });
    try {
      const router = TestBed.inject(Router);
      const fixture = TestBed.createComponent(App);
      fixture.detectChanges();
      await router.navigateByUrl('/scouts/upcoming/event/20?extra=private#fragment');
      await fixture.whenStable();
      fixture.detectChanges();

      const root = fixture.nativeElement as HTMLElement;
      const input = root.querySelector<HTMLInputElement>('#activity-share-link')!;
      const url = `${window.location.origin}/scouts/upcoming/event/20?app=scouting&service=1stmarown-scouts&src=share&typ=link`;
      expect(root.querySelector('.share-card')?.textContent).toContain('share this link with anyone');
      expect(input.readOnly).toBe(true);
      expect(input.value).toBe(url);
      const whatsApp = new URL(root.querySelector<HTMLAnchorElement>('.whatsapp-share')!.href);
      expect(root.querySelector('.whatsapp-share svg')?.getAttribute('aria-hidden')).toBe('true');
      expect(whatsApp.origin).toBe('https://wa.me');
      const message = whatsApp.searchParams.get('text')!;
      const lines = message.split('\n');
      expect(lines[0]).toBe('Our next event is *"Camp"* on *1 January 2099, time to be confirmed*.');
      expect(lines[1]).toBe('');
      expect(lines[2]).toBe('You can find more details about this event by visiting: ');
      expect(lines[3]).toMatch(/^https?:\/\//);
      expect(lines[4]).toBe('');
      expect(lines[5]).toBe('We look forward to seeing your Scout!');
      const whatsAppActivity = new URL(lines[3]);
      expect(whatsAppActivity.origin).toBe('https://apps.programx.co.uk');
      expect(whatsAppActivity.pathname).toBe('/scouts/upcoming/event/20');
      expect(whatsAppActivity.searchParams.get('app')).toBe('scouting');
      expect(whatsAppActivity.searchParams.get('service')).toBe('1stmarown-scouts');
      expect(whatsAppActivity.searchParams.get('src')).toBe('whatsapp');
      expect(whatsAppActivity.searchParams.get('typ')).toBe('vanilla');
      expect(whatsAppActivity.searchParams.has('extra')).toBe(false);
      expect(whatsAppActivity.hash).toBe('');
      const svg = root.querySelector<SVGElement>('.share-qr svg')!;
      const size = Number(svg.getAttribute('viewBox')!.split(' ')[2]);
      const scale = 4;
      const width = size * scale;
      const pixels = new Uint8ClampedArray(width * width * 4).fill(255);
      const path = svg.querySelector('path')!.getAttribute('d')!;
      for (const match of path.matchAll(/M(\d+) (\d+)h1v1h-1z/g)) {
        const x = Number(match[1]) * scale;
        const y = Number(match[2]) * scale;
        for (let dy = 0; dy < scale; dy++) {
          for (let dx = 0; dx < scale; dx++) {
            const offset = ((y + dy) * width + x + dx) * 4;
            pixels[offset] = pixels[offset + 1] = pixels[offset + 2] = 0;
          }
        }
      }
      expect(jsQR(pixels, width, width)?.data).toBe(url);

      const button = root.querySelector<HTMLButtonElement>('.share-link button')!;
      button.click();
      await fixture.whenStable();
      fixture.detectChanges();
      expect(writeText).toHaveBeenCalledWith(url);
      expect(root.querySelector('.share-card [role="status"]')?.textContent).toContain('Link copied');
      button.click();
      await fixture.whenStable();
      fixture.detectChanges();
      expect(root.querySelector('.share-card [role="alert"]')?.textContent).toContain('copy it manually');

      await router.navigateByUrl('/scouts/upcoming/meeting/21');
      await fixture.whenStable();
      fixture.detectChanges();
      expect(root.querySelector<HTMLInputElement>('#activity-share-link')?.value)
        .toBe(`${window.location.origin}/scouts/upcoming/meeting/21?app=scouting&service=1stmarown-scouts&src=share&typ=link`);
      const meetingMessage = new URL(root.querySelector<HTMLAnchorElement>('.whatsapp-share')!.href).searchParams.get('text')!;
      expect(meetingMessage).toContain('Our next meeting is *"Camp"* on *1 January 2099 18:30 – 20:00*.');
      expect(meetingMessage).toContain('You can find more details about this meeting by visiting: \nhttp');
      const meetingUrl = new URL(meetingMessage.split('\n')[3]);
      expect(meetingUrl.origin).toBe('https://apps.programx.co.uk');
      expect(meetingUrl.pathname).toBe('/scouts/upcoming/meeting/21');
      expect(meetingUrl.searchParams.get('app')).toBe('scouting');
      expect(meetingUrl.searchParams.get('service')).toBe('1stmarown-scouts');
      expect(root.querySelector('.share-card [role="alert"]')).toBeNull();
    } finally {
      if (clipboard) Object.defineProperty(navigator, 'clipboard', clipboard);
      else Reflect.deleteProperty(navigator, 'clipboard');
    }
  });

  it('prevents retrying a rate-limited activity before Retry-After', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockRejectedValue(new ApiRequestError('Busy', 429, '60'));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/scouts/upcoming/event/20');
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('[role="alert"]')?.textContent).toContain('Rate limit reached');
    expect(root.querySelector<HTMLButtonElement>('.detail-error button')?.disabled).toBe(true);
    fixture.destroy();
  });

  it('shows the requested weekday abbreviations on activity cards', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    const labels = ['MON', 'TUES', 'WED', 'THUR', 'FRI', 'SAT', 'SUN'];
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue(labels.map((_, index) => ({
      id: `${index}`, type: 'meeting' as const, title: 'Meeting',
      date: `2099-01-${String(index + 5).padStart(2, '0')}`,
      startTime: null, endTime: null, needsHelpers: null, badges: null, durationDays: null
    })));
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    expect(Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('.activity-weekday'),
      element => element.textContent?.trim())).toEqual(labels);
  });

  it('only displays durations for multi-day events', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getHome').mockResolvedValue({ user: null, context: '', services: [] });
    const activity = {
      date: '2099-01-02', startTime: null, endTime: null, needsHelpers: null, badges: null
    };
    vi.spyOn(api, 'listUpcomingScoutsActivities').mockResolvedValue([
      { ...activity, id: '1', type: 'event', title: 'Two days', durationDays: 2 },
      { ...activity, id: '2', type: 'event', title: 'One day', durationDays: 1 },
      { ...activity, id: '3', type: 'event', title: 'Unknown duration', durationDays: null },
      { ...activity, id: '4', type: 'meeting', title: 'Meeting', durationDays: 4 }
    ]);
    vi.spyOn(api, 'listScoutsRss').mockResolvedValue({ items: [], unavailableSources: [] });
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await router.navigateByUrl('/?service=1stmarown-scouts');
    await fixture.whenStable();
    fixture.detectChanges();

    const cards = (fixture.nativeElement as HTMLElement).querySelectorAll('.activity-card');
    expect(cards[0].querySelector('.activity-duration')?.textContent?.trim()).toBe('2 days');
    for (const card of Array.from(cards).slice(1)) {
      expect(card.querySelector('.activity-duration')).toBeNull();
    }
  });

  it('routes local OSM authorization through the development proxy and rejects external URLs', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify({ url: `${window.location.protocol}//${window.location.hostname}:5202/api/admin/osm/launch?state=test` }), { status: 200 })
    );
    const client = new LiveApiClient();
    expect(await client.startOsmAuthorization()).toBe(`${window.location.origin}/api/admin/osm/launch?state=test`);
    fetchMock.mockResolvedValue(new Response(JSON.stringify({ url: 'https://example.test/api/admin/osm/launch?state=test' }), { status: 200 }));
    await expect(client.startOsmAuthorization()).rejects.toThrow('Invalid OSM authorization URL.');
  });

  it('validates OSM status responses', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify({ health: 'healthy', latestCachedAt: '2027-01-01T10:00:00Z',
        requestedScopes: ['section:event:read'], grantedScopes: null }), { status: 200 })
    );
    const client = new LiveApiClient();
    expect(await client.getOsmStatus()).toEqual({ health: 'healthy', latestCachedAt: '2027-01-01T10:00:00Z',
      requestedScopes: ['section:event:read'], grantedScopes: null });
    expect(String(fetchMock.mock.calls[0][0])).toContain('/api/admin/osm/cache/status');
    for (const response of [
      { health: 'unknown', latestCachedAt: null, requestedScopes: null, grantedScopes: null },
      { health: 'healthy', latestCachedAt: 'not a date', requestedScopes: null, grantedScopes: null },
      { health: 'healthy' },
      { health: 'healthy', latestCachedAt: null, requestedScopes: ['bad scope'], grantedScopes: null }
    ]) {
      fetchMock.mockResolvedValue(new Response(JSON.stringify(response), { status: 200 }));
      await expect(client.getOsmStatus()).rejects.toThrow('Invalid OSM status.');
    }
  });

  it('validates No and Absent attendance marks and their score status', async () => {
    const row = { memberId: '1', name: 'Scout', patrolName: 'Foxes', present: null, mark: 'No', alreadyScored: false };
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify({ date: '2027-01-08', revision: 'revision', rows: [row] }), { status: 200 })
    );
    const client = new LiveApiClient();
    expect((await client.previewScoutAttendance('2027-01-08')).rows[0].present).toBeNull();
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      date: '2027-01-08', revision: 'revision', rows: [{ ...row, mark: 'Absent' }]
    }), { status: 200 }));
    expect((await client.previewScoutAttendance('2027-01-08')).rows[0].mark).toBe('Absent');
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      date: '2027-01-08', revision: 'revision', rows: [{ ...row, present: false }]
    }), { status: 200 }));
    await expect(client.previewScoutAttendance('2027-01-08')).rejects.toThrow();
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      date: '2027-01-08', revision: 'revision', rows: [{ ...row, present: undefined }]
    }), { status: 200 }));
    await expect(client.previewScoutAttendance('2027-01-08')).rejects.toThrow();
  });

  it('validates section file metadata and reports download errors', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify([{ id: '42', name: 'Guide.pdf', sizeBytes: 3 }]), { status: 200 })
    );
    const client = new LiveApiClient();
    expect(await client.listScoutsFiles()).toEqual([{ id: '42', name: 'Guide.pdf', sizeBytes: 3 }]);
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ id: '../42', name: 'Guide.pdf', sizeBytes: 3 }]), { status: 200 }));
    await expect(client.listScoutsFiles()).rejects.toThrow('Invalid Scouts file.');
    fetchMock.mockResolvedValue(new Response(null, { status: 502 }));
    await expect(client.getScoutsFile('42')).rejects.toThrow('File download failed (502).');
  });

  it('reads and filters Scout request usernames', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify({
      items: [{ id: 1, recordedAt: '2026-09-01T10:00:00Z', page: '/scouts/messages', username: 'leader',
        source: null, type: null, parentPortal: false, referrer: null, statusCode: null, durationMs: null, browser: '' }],
      page: 1, pageSize: 20, totalCount: 1
    }), { status: 200 }));
    const client = new LiveApiClient();
    const result = await client.listScoutRequests({ termId: 'term-1', page: 1, sortBy: 'username', sortDirection: 'asc', username: 'leader' });
    expect(result.items[0].username).toBe('leader');
    expect(String(fetchMock.mock.calls[0][0])).toContain('username=leader');
  });

  it('validates activity file responses and reports an older API as unavailable', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify([{ id: '42', name: 'Guide.pdf', sizeBytes: 3 }]), { status: 200 })
    );
    const client = new LiveApiClient();
    expect(await client.listUpcomingScoutsFiles('meeting', '10')).toEqual([{ id: '42', name: 'Guide.pdf', sizeBytes: 3 }]);
    expect(String(fetchMock.mock.calls[0][0])).toContain('/scouts/upcoming/meeting/10/files');
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ id: '../42', name: 'Guide.pdf', sizeBytes: 3 }]), { status: 200 }));
    await expect(client.listUpcomingScoutsFiles('event', '20')).rejects.toThrow('Invalid Scouts file.');
    fetchMock.mockResolvedValue(new Response(null, { status: 404 }));
    await expect(client.listUpcomingScoutsFiles('event', '20')).rejects.toThrow();
    await expect(client.getUpcomingScoutsFile('event', '20', '42')).rejects.toThrow('File download failed (404).');
    expect(String(fetchMock.mock.calls.at(-1)?.[0])).toContain('/scouts/upcoming/event/20/files/42');
  });

  it('validates event kit-list data from the detail API', async () => {
    const activity = {
      id: '20', type: 'event', title: 'Camp', date: '2099-01-02',
      startTime: null, endTime: null, needsHelpers: null, badges: null, durationDays: null
    };
    const kitList = { name: 'Camp kit', instructions: null,
      items: [{ heading: 'Clothing', name: 'Coat', description: null, quantity: 2 }] };
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify({ activity, description: null, kitList }), { status: 200 })
    );
    const client = new LiveApiClient();
    const legacyDetail = await client.getUpcomingScoutsActivity('event', '20');
    expect(legacyDetail.kitList).toEqual(kitList);
    expect(legacyDetail.attendanceLimitUnavailable).toBe(true);
    expect(legacyDetail.bookingSettings).toBeNull();
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      activity, description: null, kitList, maximumAttendees: 12, attendanceLimitUnavailable: false
    }), { status: 200 }));
    expect((await client.getUpcomingScoutsActivity('event', '20')).maximumAttendees).toBe(12);
    const bookingSettings = { confirmationDeadline: '2098-12-20', confirmationDeadlineAvailable: true, allowChanges: false };
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      activity, description: null, kitList, bookingSettings
    }), { status: 200 }));
    expect((await client.getUpcomingScoutsActivity('event', '20')).bookingSettings).toEqual(bookingSettings);
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      activity, description: null, kitList, bookingSettings: { ...bookingSettings, confirmationDeadline: '2099-02-30' }
    }), { status: 200 }));
    await expect(client.getUpcomingScoutsActivity('event', '20')).rejects.toThrow('Invalid Scouts booking settings.');
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      activity, description: null, kitList, maximumAttendees: -1, attendanceLimitUnavailable: false
    }), { status: 200 }));
    await expect(client.getUpcomingScoutsActivity('event', '20')).rejects.toThrow('Invalid Scouts attendance limit.');
    fetchMock.mockResolvedValue(new Response(JSON.stringify({ activity, description: null }), { status: 200 }));
    expect((await client.getUpcomingScoutsActivity('event', '20')).kitListUnavailable).toBe(true);
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      activity, description: null, kitList: { ...kitList, items: [{ ...kitList.items[0], quantity: 0 }] }
    }), { status: 200 }));
    await expect(client.getUpcomingScoutsActivity('event', '20')).rejects.toThrow('Invalid Scouts kit item.');
  });

  it('validates every meeting schedule field from the API', async () => {
    const schedule = { preparation: 'Prepare', startOfMeeting: null, games: 'Games', activity: 'Activity', endOfMeeting: 'Finish', activities: [], staffing: null };
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify(schedule), { status: 200 })
    );
    const client = new LiveApiClient();
    expect(await client.getMeetingSchedule('10')).toEqual(schedule);
    expect(String(fetchMock.mock.calls[0][0])).toContain('/scouts/upcoming/meeting/10/schedule');
    fetchMock.mockResolvedValue(new Response(JSON.stringify({ ...schedule, games: 42 }), { status: 200 }));
    await expect(client.getMeetingSchedule('10')).rejects.toThrow('Invalid');
    const { endOfMeeting: _endOfMeeting, ...incomplete } = schedule;
    fetchMock.mockResolvedValue(new Response(JSON.stringify(incomplete), { status: 200 }));
    await expect(client.getMeetingSchedule('10')).rejects.toThrow('Invalid meeting schedule');
    fetchMock.mockResolvedValue(new Response(JSON.stringify({ ...schedule, activities: [{ id: '1', title: 'Invalid' }] }), { status: 200 }));
    await expect(client.getMeetingSchedule('10')).rejects.toThrow('Invalid');
  });

  it('validates at-home details from the API', async () => {
    const activity = {
      id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02', atHomeEnabled: true
    };
    const selected = { id: '201', title: 'Activity', description: null, resources: 'Resources', instructions: 'Instructions' };
    const atHome = { introduction: 'Welcome', activities: [selected] };
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify({ activity, description: null, atHome, atHomeUnavailable: false }), { status: 200 })
    );
    const client = new LiveApiClient();
    expect((await client.getUpcomingScoutsActivity('meeting', '10')).atHome).toEqual(atHome);
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      activity, description: null, atHome: { ...atHome, activities: [selected, selected] }, atHomeUnavailable: false
    }), { status: 200 }));
    await expect(client.getUpcomingScoutsActivity('meeting', '10')).rejects.toThrow('Invalid at-home activity.');
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      activity: { ...activity, atHomeEnabled: false }, description: null, atHome, atHomeUnavailable: false
    }), { status: 200 }));
    await expect(client.getUpcomingScoutsActivity('meeting', '10')).rejects.toThrow('Invalid at-home details.');
    fetchMock.mockResolvedValue(new Response(JSON.stringify({
      activity, description: null, atHome: null, atHomeUnavailable: true
    }), { status: 200 }));
    expect((await client.getUpcomingScoutsActivity('meeting', '10')).atHomeUnavailable).toBe(true);
  });

  it('shows adult helper information for each activity detail', async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'getUpcomingScoutsActivity').mockImplementation(async (type, id) => ({
      activity: {
        id, type, title: 'Meeting', date: '2099-01-02', startTime: null, endTime: null,
        needsHelpers: id === '10' ? true : id === '30' ? null : false,
        helpersRequired: id === '10' ? 1 : id === '20' ? 2 : id === '40' ? 0 : null,
        badges: null, durationDays: null
      },
      description: null, kitList: null, maximumAttendees: null, attendanceLimitUnavailable: false, bookingSettings: null
    }));
    const router = TestBed.inject(Router);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const cases = [
      { id: '10', css: 'helper-needed', text: 'We need more adult helpers', count: 'requested 1 adult.' },
      { id: '20', css: 'helper-welcome', text: 'more are always welcome', count: 'requested 2 adults.' },
      { id: '30', css: '', text: 'Helper availability is currently unavailable', count: 'number of adults requested is currently unavailable' },
      { id: '40', css: 'helper-welcome', text: 'more are always welcome', count: 'requested 0 adults.' }
    ];
    for (const testCase of cases) {
      await router.navigateByUrl(`/scouts/upcoming/meeting/${testCase.id}`);
      await fixture.whenStable();
      fixture.detectChanges();
      const card = (fixture.nativeElement as HTMLElement).querySelector('.detail-side .helper-card')!;
      expect(card.textContent).toContain(testCase.text);
      expect(card.textContent).toContain(testCase.count);
      expect(card.textContent).toContain('WhatsApp');
      expect(card.querySelector('a')?.getAttribute('href')).toBe('https://www.onlinescoutmanager.co.uk/login.php');
      expect(card.classList.contains('helper-needed')).toBe(testCase.css === 'helper-needed');
      expect(card.classList.contains('helper-welcome')).toBe(testCase.css === 'helper-welcome');
    }
  });

  it('validates upcoming activity times and helper status from the API', async () => {
    const activity = {
      id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02',
      startTime: '18:30', endTime: null, needsHelpers: true, helpersRequired: 2,
      badges: [{ name: 'Teamwork', imageUrl: 'https://oymcdn.co.uk/sites/onlinescoutmanager.co.uk/badge_images/img_1.png' }],
      durationDays: 4
    };
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify([activity]), { status: 200 })
    );
    const client = new LiveApiClient();
    expect(await client.listUpcomingScoutsActivities()).toEqual([{ ...activity, atHomeEnabled: null, description: null, descriptionUnavailable: false }]);
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{
      id: '10', type: 'meeting', title: 'Meeting', date: '2099-01-02'
    }]), { status: 200 }));
    expect(await client.listUpcomingScoutsActivities()).toEqual([{
      ...activity, startTime: null, endTime: null, needsHelpers: null, helpersRequired: null, badges: null, durationDays: null, atHomeEnabled: null,
      description: null, descriptionUnavailable: false
    }]);
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ ...activity, startTime: '25:00' }]), { status: 200 }));
    await expect(client.listUpcomingScoutsActivities()).rejects.toThrow('Invalid Scouts activity time.');
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ ...activity, needsHelpers: 'yes' }]), { status: 200 }));
    await expect(client.listUpcomingScoutsActivities()).rejects.toThrow('Invalid Scouts activity helper status.');
    for (const helpersRequired of [-1, 1.5, '2']) {
      fetchMock.mockResolvedValue(new Response(JSON.stringify([{ ...activity, helpersRequired }]), { status: 200 }));
      await expect(client.listUpcomingScoutsActivities()).rejects.toThrow('Invalid Scouts activity helper count.');
    }
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ ...activity, atHomeEnabled: 'yes' }]), { status: 200 }));
    await expect(client.listUpcomingScoutsActivities()).rejects.toThrow('Invalid Scouts at-home status.');
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ ...activity, description: 1 }]), { status: 200 }));
    await expect(client.listUpcomingScoutsActivities()).rejects.toThrow('Invalid activity description response.');
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ ...activity, descriptionUnavailable: 'yes' }]), { status: 200 }));
    await expect(client.listUpcomingScoutsActivities()).rejects.toThrow('Invalid Scouts activity description status.');
    for (const durationDays of [0, -1, 1.5, '4']) {
      fetchMock.mockResolvedValue(new Response(JSON.stringify([{ ...activity, durationDays }]), { status: 200 }));
      await expect(client.listUpcomingScoutsActivities()).rejects.toThrow('Invalid Scouts activity duration.');
    }
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ ...activity, badges: [] }]), { status: 200 }));
    expect((await client.listUpcomingScoutsActivities())[0].badges).toEqual([]);
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ ...activity, badges: null }]), { status: 200 }));
    expect((await client.listUpcomingScoutsActivities())[0].badges).toBeNull();
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ ...activity, badges: [{ name: 'Badge', imageUrl: 'https://evil.example/img.png' }] }]), { status: 200 }));
    await expect(client.listUpcomingScoutsActivities()).rejects.toThrow('Invalid Scouts badge.');
  });

  it('retains the activity request correlation ID on API failures', async () => {
    let requestId = '';
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (_url, init) => {
      requestId = new Headers(init?.headers).get('X-Correlation-ID') ?? '';
      return new Response(JSON.stringify({
        error: { code: 'unavailable', message: 'Activity information is unavailable.', details: { correlationId: requestId } }
      }), { status: 502 });
    });
    const client = new LiveApiClient();
    await expect(client.getDashboardActivityExtra('meeting', '10', 'description'))
      .rejects.toMatchObject({ status: 502, correlationId: expect.any(String) });
    expect(requestId).toMatch(/^[a-f0-9-]{36}$/);
  });

  it('parses batched extras and preserves individual failures', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response([
      { type: 'meeting', id: '10', kind: 'description', extra: { description: '[Camp]' }, correlationId: null },
      { type: 'meeting', id: '10', kind: 'at-home', extra: null, correlationId: 'ref' }
    ].map(item => JSON.stringify(item)).join('\n') + '\n', { status: 200 }));
    const client = new LiveApiClient();
    const results: DashboardActivityExtra[] = [];
    await client.listDashboardActivityExtras(item => results.push(item));
    expect(results[0].extra?.description).toBe('[Camp]');
    expect(results[1]).toMatchObject({ extra: null, correlationId: 'ref' });
    expect(fetchMock).toHaveBeenCalledTimes(1);
    fetchMock.mockResolvedValue(new Response(JSON.stringify(
      { type: 'meeting', id: '10', kind: 'files', extra: { hasFiles: 'yes' } }
    ) + '\n', { status: 200 }));
    await expect(client.listDashboardActivityExtras(() => undefined)).rejects.toThrow('Activity information is unavailable.');
  });

  it('delivers streamed batch items before the stream completes', async () => {
    let stream!: ReadableStreamDefaultController<Uint8Array>;
    const body = new ReadableStream<Uint8Array>({ start(controller) { stream = controller; } });
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(body, { status: 200 }));
    const received: string[] = [];
    const request = new LiveApiClient().listDashboardActivityExtras(item => received.push(item.id));
    const line = JSON.stringify({ type: 'meeting', id: '10', kind: 'files', extra: { hasFiles: true } }) + '\n';
    const bytes = new TextEncoder().encode(line);
    stream.enqueue(bytes.slice(0, 7));
    stream.enqueue(bytes.slice(7));
    await new Promise(resolve => setTimeout(resolve, 0));
    expect(received).toEqual(['10']);
    stream.close();
    await request;
  });

  it('validates at-home availability responses', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify([
        { type: 'meeting', id: '10', enabled: true },
        { type: 'event', id: '20', enabled: false },
        { type: 'event', id: '21', enabled: null }
      ]), { status: 200 })
    );
    const client = new LiveApiClient();
    expect(await client.listUpcomingAtHome()).toEqual([
      { type: 'meeting', id: '10', enabled: true },
      { type: 'event', id: '20', enabled: false },
      { type: 'event', id: '21', enabled: null }
    ]);
    fetchMock.mockResolvedValue(new Response(JSON.stringify([{ type: 'meeting', id: '10', enabled: 'true' }]), { status: 200 }));
    await expect(client.listUpcomingAtHome()).rejects.toThrow('Invalid upcoming at-home availability.');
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
    expect(root.querySelector('.scout-scores-rail-link')).not.toBeNull();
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
