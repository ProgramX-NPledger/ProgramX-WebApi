import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { api } from '../../core/api';
import { ApiRequestError, type ScoutsActivity } from '../../core/api-contract';
import { enableScoutsFromUrl, isScoutsEnabled, scoutsPermalink } from '../../core/scouts-session';
import { ScoutsDashboardComponent } from './scouts-dashboard';
import { describeError, isDeadlineSoon, safeColour } from './scouts-shared';

const meeting: ScoutsActivity = {
  id: '9500001',
  type: 'meeting',
  title: 'Campfire night',
  description: 'Bring a mug',
  startsAt: '2026-03-04T18:30:00+00:00',
  endsAt: '2026-03-04T20:00:00+00:00',
  backgroundColor: '#ccffcc',
  locationAvailable: true,
  kitListName: 'Camp kit',
  confirmationDeadline: null,
  needsHelpers: true,
  atHomeEnabled: true,
  attachments: [{ id: 'abc', name: 'kit.pdf', contentType: 'application/pdf', sizeBytes: 2048 }],
  parentPortalUrl: 'https://www.onlinescoutmanager.co.uk/main.php'
};

describe('Scouts session', () => {
  afterEach(() => window.sessionStorage.clear());

  it('enables the tab for the session only for the exact service id', () => {
    enableScoutsFromUrl('?service=other');
    expect(isScoutsEnabled()).toBe(false);
    enableScoutsFromUrl('?service=1stmarown-scouts');
    enableScoutsFromUrl('');
    expect(isScoutsEnabled()).toBe(true);
  });

  it('builds a permalink carrying the service parameter', () => {
    const link = new URL(scoutsPermalink('meeting', '9500001'));
    expect(link.pathname).toBe('/scouts/meeting/9500001');
    expect(link.searchParams.get('service')).toBe('1stmarown-scouts');
  });
});

describe('Scouts helpers', () => {
  it('reports rate limiting with the Retry-After wait', () => {
    const result = describeError(new ApiRequestError('x', 429, 30));
    expect(result.retryAfterSeconds).toBe(30);
    expect(result.message).toContain('30 seconds');
    expect(describeError(new ApiRequestError('x', 429)).message).toContain('try again later');
  });

  it('flags deadlines within five days only', () => {
    const now = new Date('2026-03-01T09:00:00');
    expect(isDeadlineSoon('2026-03-05', now)).toBe(true);
    expect(isDeadlineSoon('2026-03-20', now)).toBe(false);
    expect(isDeadlineSoon('2026-02-20', now)).toBe(false);
  });

  it('rejects colours that are not hex', () => {
    expect(safeColour('#4d2177', '#fff')).toBe('#4d2177');
    expect(safeColour('red; background:url(x)', '#fff')).toBe('#fff');
  });
});

describe('ScoutsDashboardComponent', () => {
  beforeEach(() => TestBed.configureTestingModule({ imports: [ScoutsDashboardComponent], providers: [provideRouter([])] }));
  afterEach(() => vi.restoreAllMocks());

  async function render() {
    const fixture = TestBed.createComponent(ScoutsDashboardComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('renders cards, banners, files and feeds from independent requests', async () => {
    vi.spyOn(api, 'getScoutsActivities').mockResolvedValue({ items: [meeting], offset: 0, limit: 50, hasMore: false });
    vi.spyOn(api, 'getScoutsFeeds').mockResolvedValue({
      items: [{ title: 'Post', url: 'https://example.test/p', publishedAt: null, summary: null, source: 'UK Scouts', pillColour: '#1d4ed8' }],
      unavailableSources: ['Manx Scouts Events']
    });
    const root = await render();

    expect(root.querySelector('.activity-card')?.textContent).toContain('Campfire night');
    expect(root.textContent).toContain('Location is available');
    expect(root.textContent).toContain('This meeting needs more helpers');
    expect(root.textContent).toContain('Participate at Home using Parent Portal');
    expect(root.querySelector('a[download]')?.getAttribute('href')).toContain('/attachments/abc');
    expect(root.textContent).toContain('Post');
    expect(root.textContent).toContain('Manx Scouts Events is currently unavailable');
  });

  it('shows a rate-limit message, disables retry for Retry-After and does not retry automatically', async () => {
    const activities = vi.spyOn(api, 'getScoutsActivities').mockRejectedValue(new ApiRequestError('slow', 429, 60));
    vi.spyOn(api, 'getScoutsFeeds').mockResolvedValue({ items: [], unavailableSources: [] });
    const root = await render();

    expect(root.querySelector('[role="alert"]')?.textContent).toContain('60 seconds');
    expect(root.querySelector<HTMLButtonElement>('[role="alert"] button')?.disabled).toBe(true);
    expect(activities).toHaveBeenCalledTimes(1);
  });

  it('shows an empty state and a retryable error independently', async () => {
    vi.spyOn(api, 'getScoutsActivities').mockResolvedValue({ items: [], offset: 0, limit: 50, hasMore: false });
    vi.spyOn(api, 'getScoutsFeeds').mockRejectedValue(new Error('Feeds down'));
    const root = await render();

    expect(root.textContent).toContain('no upcoming meetings or events');
    expect(root.querySelector('[role="alert"]')?.textContent).toContain('Feeds down');
    expect(root.querySelector<HTMLButtonElement>('[role="alert"] button')?.disabled).toBe(false);
  });
});
