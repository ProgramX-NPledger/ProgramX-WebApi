import { TestBed } from '@angular/core/testing';
import { api } from '../../core/api';
import type { ScoutScoreDashboard, ScoutScoreTerm } from '../../core/api-contract';
import { ScoutScoresPageComponent } from './scout-scores-page';

describe('ScoutScoresPageComponent', () => {
  const terms: ScoutScoreTerm[] = [{
    id: 'term-1',
    name: 'Winter term',
    startDate: '2026-12-01T00:00:00Z',
    endDate: '2027-03-31T00:00:00Z',
    isCurrent: true
  }];
  const dashboard: ScoutScoreDashboard = {
    termId: 'term-1',
    termName: 'Winter term',
    startDate: terms[0].startDate,
    endDate: terms[0].endDate,
    series: [{
      patrolId: 'patrol-1',
      patrolName: 'Beavers',
      points: [
        { date: terms[0].startDate, total: 0 },
        { date: '2026-12-28T00:00:00Z', total: 2 },
        { date: terms[0].endDate, total: 2 }
      ],
      observedPoints: [{ date: '2026-12-28T00:00:00Z', total: 2 }]
    }],
    patrols: [{
      patrolId: 'patrol-1',
      patrolName: 'Beavers',
      currentTotal: 2,
      weeklyDifference: 1,
      currentWeekScores: [],
      latestScoringWeek: {
        startDate: '2026-12-14T00:00:00Z',
        endDate: '2026-12-20T00:00:00Z',
        previousStartDate: '2026-12-07T00:00:00Z',
        previousEndDate: '2026-12-13T00:00:00Z',
        difference: -2,
        scores: [{ date: '2026-12-15T00:00:00Z', score: 1, reason: 'Attended session' }]
      }
    }],
    previousWeekActivity: [
      { date: '2026-12-13T00:00:00Z', patrolName: 'Beavers', reason: 'Won game', score: 1 },
      { date: '2026-12-07T00:00:00Z', patrolName: 'Wolves', reason: 'Did not attend', score: -1 }
    ],
    undisplayedWeeks: { count: 0, mostRecentDisplayedWeekStart: '2026-12-28T00:00:00Z', mostRecentDisplayedWeekEnd: '2027-01-03T00:00:00Z' },
    activityWeek: {
      isCurrentWeek: true, startDate: '2026-12-07T00:00:00Z', endDate: '2026-12-13T00:00:00Z',
      scores: [
        { date: '2026-12-13T00:00:00Z', patrolName: 'Beavers', reason: 'Won game', score: 1 },
        { date: '2026-12-07T00:00:00Z', patrolName: 'Wolves', reason: 'Did not attend', score: -1 }
      ]
    },
    includesUndisplayed: false
  };

  beforeEach(async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'listScoutScoreTerms').mockResolvedValue(terms);
    vi.spyOn(api, 'getScoutScoreDashboard').mockResolvedValue(dashboard);
    await TestBed.configureTestingModule({ imports: [ScoutScoresPageComponent] }).compileComponents();
  });

  afterEach(() => vi.restoreAllMocks());

  it('shows one randomly selected Best Patrol tip below the dashboard', () => {
    const random = vi.spyOn(Math, 'random');
    for (const [value, expected] of [
      [0, "Attend sessions to gain a point, or tell a Leader if a session can't be attended."],
      [0.999, 'Be a Duty Patrol Leader.']
    ] as const) {
      random.mockReturnValue(value);
      const fixture = TestBed.createComponent(ScoutScoresPageComponent);
      fixture.detectChanges();
      const root = fixture.nativeElement as HTMLElement;
      const card = root.querySelector('.best-patrol-tip')!;
      expect(root.querySelector('[aria-labelledby="dashboard-heading"]')?.nextElementSibling).toBe(card);
      expect(card.querySelector('h2')?.textContent).toContain('Ways to help win Best Patrol');
      expect(card.querySelector('svg[lucideLightbulb]')).not.toBeNull();
      expect(card.querySelectorAll('p')).toHaveLength(1);
      expect(card.querySelector('p')?.textContent).toBe(expected);
      random.mockReturnValue(0.5);
      fixture.detectChanges();
      expect(card.querySelector('p')?.textContent).toBe(expected);
      fixture.destroy();
    }
  });

  it('sorts score reasons alphabetically', async () => {
    vi.spyOn(api, 'listScoutScoreReasons').mockResolvedValue([
      { id: '1', name: 'Won game', score: 1 },
      { id: '2', name: 'attended session', score: 1 },
      { id: '3', name: 'Did not attend', score: -1 }
    ]);
    const component = TestBed.createComponent(ScoutScoresPageComponent).componentInstance;

    await component.loadReasons();

    expect(component.reasons().map(reason => reason.name)).toEqual(['attended session', 'Did not attend', 'Won game']);
  });

  it('renders public Patrol totals without offering management access to guests', async () => {
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('h1')?.textContent).toContain('Scout scores');
    expect(root.querySelector('.page-heading .eyebrow--plain')?.textContent).toBe('1st Marown Scouts');
    expect(root.textContent).toContain('Beavers');
    expect(root.textContent).toContain('+2');
    expect(root.querySelector('.undisplayed-warning')).toBeNull();
    expect([...root.querySelectorAll('button')].some(button => button.textContent?.includes('Manage scores'))).toBe(false);
  });

  it('matches Patrol card markers to chart lines by Patrol ID', async () => {
    const beavers = dashboard.patrols[0];
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard,
      series: [
        dashboard.series[0],
        { ...dashboard.series[0], patrolId: 'patrol-2', patrolName: 'Wolves' }
      ],
      patrols: [{ ...beavers, patrolId: 'patrol-2', patrolName: 'Wolves' }, beavers]
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const lines = root.querySelectorAll<SVGPathElement>('.score-chart path');
    const cards = root.querySelectorAll<HTMLElement>('.patrol-card');
    expect(cards).toHaveLength(2);
    expect(cards[0].querySelector('h2')?.textContent).toContain('Wolves');
    expect(cards[1].querySelector('h2')?.textContent).toContain('Beavers');
    expect(root.querySelector('.patrol-card .eyebrow')).toBeNull();
    for (const [cardIndex, lineIndex] of [[0, 1], [1, 0]]) {
      const marker = cards[cardIndex].querySelector<HTMLElement>('.patrol-color');
      const expected = document.createElement('span');
      expected.style.backgroundColor = lines[lineIndex].getAttribute('stroke')!;
      expect(marker?.style.backgroundColor).toBe(expected.style.backgroundColor);
      expect(marker?.getAttribute('aria-hidden')).toBe('true');
    }
  });

  it('reports an unavailable chart colour when the Patrol has no matching series', async () => {
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({ ...dashboard, series: [] });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const card = (fixture.nativeElement as HTMLElement).querySelector('.patrol-card');
    expect(card?.textContent).toContain('Chart colour unavailable');
    expect(card?.querySelector('.patrol-color')).toBeNull();
  });

  it('breaks chart lines across missing Patrol weeks and marks isolated score dates', async () => {
    const observedPoints = [
      { date: '2026-12-02T00:00:00Z', total: 1 },
      { date: '2026-12-03T00:00:00Z', total: 2 },
      { date: '2026-12-08T00:00:00Z', total: 3 },
      { date: '2026-12-22T00:00:00Z', total: 4 }
    ];
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard, series: [{ ...dashboard.series[0], observedPoints }]
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const chart = (fixture.nativeElement as HTMLElement).querySelector('.score-chart');
    const path = chart?.querySelector('path')?.getAttribute('d') ?? '';
    expect(path.match(/M/g)).toHaveLength(2);
    expect(path.match(/L/g)).toHaveLength(2);
    expect(chart?.querySelectorAll('circle')).toHaveLength(4);
    const circles = chart?.querySelectorAll('circle');
    const axisEnd = Number(chart?.querySelector('line[y1="276"][y2="276"]')?.getAttribute('x2'));
    expect(Number(circles?.[0].getAttribute('cx'))).toBeGreaterThan(54);
    expect(Number(circles?.[3].getAttribute('cx'))).toBeLessThan(axisEnd);
  });

  it('labels every Monday across partial weeks and the year boundary', async () => {
    const points = [
      { date: '2026-12-30T00:00:00Z', total: 1 },
      { date: '2027-01-04T00:00:00Z', total: 2 },
      { date: '2027-01-12T00:00:00Z', total: 3 }
    ];
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard, startDate: points[0].date, endDate: points[2].date,
      series: [{ ...dashboard.series[0], points, observedPoints: points }]
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const chart = (fixture.nativeElement as HTMLElement).querySelector('.score-chart');
    const labels = chart?.querySelectorAll('.chart-week-label');
    expect([...labels ?? []].map(label => label.textContent?.trim())).toEqual([
      '28 Dec 2026', '4 Jan 2027', '11 Jan 2027'
    ]);
    expect(Number(labels?.[1].getAttribute('x'))).toBeCloseTo(
      Number(chart?.querySelectorAll('circle')[1].getAttribute('cx')));
  });

  it('keeps every weekly label readable for long terms and handles a one-day term', async () => {
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const component = fixture.componentInstance;
    const ticks = component.chartWeekTicks(dashboard);
    expect(ticks).toHaveLength(18);
    expect(component.chartWidth(dashboard)).toBeGreaterThan(900);
    expect(ticks[1].x - ticks[0].x).toBeGreaterThan(85);

    const oneDay = { ...dashboard, startDate: '2026-12-30T00:00:00Z', endDate: '2026-12-30T00:00:00Z' };
    expect(component.chartWeekTicks(oneDay).map(tick => tick.date)).toEqual(['2026-12-28T00:00:00.000Z']);
    expect(Number.isFinite(component.chartWeekTicks(oneDay)[0].x)).toBe(true);
  });

  it('shows all term weeks without plotting lines when there are no scores', async () => {
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({ ...dashboard, series: [], patrols: [] });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelectorAll('.chart-week-label')).toHaveLength(18);
    expect(root.querySelectorAll('.score-chart path, .score-chart circle')).toHaveLength(0);
    expect(root.textContent).toContain('No displayed scores have been recorded for this term yet.');
  });

  it('warns about undisplayed weeks and identifies the latest displayed week', async () => {
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard,
      undisplayedWeeks: { count: 2, mostRecentDisplayedWeekStart: '2026-12-14T00:00:00Z', mostRecentDisplayedWeekEnd: '2026-12-20T00:00:00Z' }
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const panel = (fixture.nativeElement as HTMLElement).querySelector('.undisplayed-warning');
    expect(panel?.textContent).toContain('There are 2 weeks of scores not displayed.');
    expect(panel?.querySelector('.undisplayed-warning-detail')?.textContent).toContain('14 Dec 2026 – 20 Dec 2026');
  });

  it('tells scouting users that they are seeing undisplayed scores', async () => {
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard, includesUndisplayed: true,
      undisplayedWeeks: { count: 2, mostRecentDisplayedWeekStart: '2026-12-14T00:00:00Z', mostRecentDisplayedWeekEnd: '2026-12-20T00:00:00Z' }
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const panel = root.querySelector('.all-scores-notice.alert-success');
    expect(panel?.textContent).toContain("You're seeing all Scores because you're logged in with the scouting role.");
    expect(panel?.querySelector('.undisplayed-warning-detail')?.textContent).toContain('only see until 14 Dec 2026 – 20 Dec 2026.');
    expect(root.querySelector('.alert-warning.undisplayed-warning')).toBeNull();
  });

  it('reports when hidden scores exist without any displayed scores', async () => {
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard, series: [], patrols: [],
      undisplayedWeeks: { count: 1, mostRecentDisplayedWeekStart: null, mostRecentDisplayedWeekEnd: null }
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const panel = (fixture.nativeElement as HTMLElement).querySelector('.undisplayed-warning');
    expect(panel?.textContent).toContain('There is 1 week of scores not displayed.');
    expect(panel?.textContent).toContain('No displayed scores have been recorded');
  });

  it('does not draw synthetic chart lines with an older API response', async () => {
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard, series: [{ ...dashboard.series[0], observedPoints: null }], undisplayedWeeks: null
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.score-chart')).toBeNull();
    expect(root.textContent).toContain('Chart data is unavailable. The API must be updated.');
    expect(root.textContent).toContain('Undisplayed score information is unavailable.');
  });

  it('shows this week activity and its dates below the Patrol cards', async () => {
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const panel = root.querySelector('.activity-week-panel') as HTMLElement;
    expect(root.querySelector('.patrol-grid')?.nextElementSibling).toBe(panel);
    expect(panel.querySelector('h2')?.textContent).toContain("This week's activity");
    const card = root.querySelector('.patrol-card');
    expect(card?.textContent).toContain('Latest scoring week vs previous week');
    expect(card?.textContent).toContain('14 Dec 2026');
    expect(card?.textContent).toContain('7 Dec 2026');
    expect(card?.textContent).toContain('-2');
    expect(card?.textContent).toContain('Attended session');
    expect(panel.querySelector('.activity-week-dates')?.textContent).toContain('· 7 Dec 2026 – 13 Dec 2026');
    const rows = panel.querySelectorAll('tbody tr');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('Beavers');
    expect(rows[0].textContent).toContain('Won game');
    expect(rows[0].textContent).toContain('+1');
    expect(rows[1].textContent).toContain('Wolves');
    expect(rows[1].textContent).toContain('-1');
  });

  it('shows the latest scoring week for a past term', async () => {
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard, activityWeek: { ...dashboard.activityWeek!, isCurrentWeek: false }
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const panel = (fixture.nativeElement as HTMLElement).querySelector('.activity-week-panel');
    expect(panel?.querySelector('h2')?.textContent).toContain("Latest week's activity");
    expect(panel?.querySelector('.activity-week-dates')?.textContent).toContain('· 7 Dec 2026 – 13 Dec 2026');
  });

  it('shows an empty state when no scores were recorded in the activity week', async () => {
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard, activityWeek: { isCurrentWeek: true, startDate: '2026-12-07T00:00:00Z', endDate: '2026-12-13T00:00:00Z', scores: [] }
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const panel = (fixture.nativeElement as HTMLElement).querySelector('.activity-week-panel');
    expect(panel?.textContent).toContain('No displayed scores were recorded in this activity week.');
    expect(panel?.querySelector('.activity-week-dates')).not.toBeNull();
    expect(panel?.querySelector('table')).toBeNull();
  });

  it('omits week dates when a past term has no displayed scores', async () => {
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard, activityWeek: { isCurrentWeek: false, startDate: null, endDate: null, scores: [] }
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const panel = (fixture.nativeElement as HTMLElement).querySelector('.activity-week-panel');
    expect(panel?.textContent).toContain("Latest week's activity");
    expect(panel?.querySelector('.activity-week-dates')).toBeNull();
    expect(panel?.textContent).toContain('No displayed scores were recorded');
  });

  it('reports unavailable activity without hiding the dashboard', async () => {
    vi.mocked(api.getScoutScoreDashboard).mockResolvedValue({
      ...dashboard, activityWeek: null,
      patrols: dashboard.patrols.map(patrol => ({ ...patrol, latestScoringWeek: null }))
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.patrol-card')?.textContent).toContain('Beavers');
    expect(root.querySelector('.activity-week-panel')?.textContent).toContain('Weekly activity is unavailable');
  });

  it('offers score management only to a user with the scouting role', async () => {
    vi.mocked(api.getCurrentUser).mockResolvedValue({
      username: 'score-manager',
      email: 'manager@example.test',
      role: 'normal',
      hasScoutsRole: false,
      roles: ['scouting']
    });
    vi.spyOn(api, 'listScoutScoreReasons').mockResolvedValue([]);
    vi.spyOn(api, 'listScoutScores').mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 15,
      totalCount: 0
    });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const manageButton = [...root.querySelectorAll('button')].find(button => button.textContent?.includes('Manage scores'));
    expect(manageButton).toBeDefined();
    manageButton?.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('#management-heading')?.textContent).toContain('Score management');
  });

  it('toggles selected scores and refreshes the ledger and dashboard', async () => {
    let finishToggle!: () => void;
    const toggle = vi.spyOn(api, 'toggleScoutScoresDisplayed').mockReturnValue(new Promise<void>(resolve => finishToggle = resolve));
    const list = vi.spyOn(api, 'listScoutScores').mockResolvedValue({ items: [], page: 1, pageSize: 15, totalCount: 0 });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    const component = fixture.componentInstance;
    component.page.set('management');
    component.isManager.set(true);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const buttons = () => [...root.querySelectorAll<HTMLButtonElement>('.table-actions button')];
    expect(buttons().map(button => button.textContent?.trim())).toEqual(['Toggle displayed', 'Delete selected (0)']);
    expect(buttons()[0].disabled).toBe(true);
    component.selectedIds.set(['shown', 'hidden']);
    fixture.detectChanges();
    buttons()[0].click();
    fixture.detectChanges();
    expect(toggle).toHaveBeenCalledWith(['shown', 'hidden']);
    expect(buttons().every(button => button.disabled)).toBe(true);
    expect(buttons()[0].textContent).toContain('Updating');
    finishToggle();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(component.selectedIds()).toEqual([]);
    expect(component.managementSuccess()).toContain('2 scores');
    expect(list).toHaveBeenCalledTimes(1);
    expect(api.getScoutScoreDashboard).toHaveBeenCalledTimes(2);
  });

  it('retains the selection and shows an error when toggling fails', async () => {
    vi.spyOn(api, 'toggleScoutScoresDisplayed').mockRejectedValue(new Error('Scores no longer available.'));
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    const component = fixture.componentInstance;
    component.page.set('management');
    component.isManager.set(true);
    component.selectedIds.set(['missing']);
    await component.toggleDisplayed();
    fixture.detectChanges();
    expect(component.selectedIds()).toEqual(['missing']);
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain('Scores no longer available.');
    expect(component.togglingDisplayed()).toBe(false);
    component.isManager.set(false);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).not.toContain('Toggle displayed');
  });

  it('shows notes, skips unmatched Members and reports skipped rows when committing', async () => {
    vi.spyOn(api, 'listScoutScores').mockResolvedValue({
      items: [], page: 1, pageSize: 15, totalCount: 0
    });
    const commit = vi.spyOn(api, 'commitScoutScoreImport').mockResolvedValue({ createdCount: 2, skippedCount: 1 });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    fixture.componentInstance.page.set('upload');
    fixture.componentInstance.importPreview.set({ rows: [
      {
        rowNumber: 2, member: 'Example Scout', scoreDate: '2026-12-28T00:00:00Z',
        reason: 'Attended session', details: 'First line\nSecond line', memberId: 'member-1',
        patrolId: 'patrol-1', patrolName: 'Beavers', reasonId: 'attended', score: 1,
        candidateReasons: [], errors: [], memberNotFound: false
      },
      {
        rowNumber: 3, member: 'Another Scout', scoreDate: '2026-12-28T00:00:00Z',
        reason: 'Attended session', details: null, memberId: 'member-2',
        patrolId: 'patrol-1', patrolName: 'Beavers', reasonId: 'attended', score: 1,
        candidateReasons: [], errors: [], memberNotFound: false
      },
      {
        rowNumber: 4, member: 'Missing Scout', scoreDate: '2026-12-28T00:00:00Z',
        reason: 'Unmapped', details: 'Do not import', memberId: null,
        patrolId: null, patrolName: null, reasonId: null, score: null,
        candidateReasons: [], errors: ['Member did not match an active OSM Member.'], memberNotFound: true
      }
    ] });
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect([...root.querySelectorAll('.preview-table th')].map(header => header.textContent?.trim())).toContain('Notes');
    const notes = root.querySelectorAll('.preview-table td.import-notes');
    expect(notes[0].textContent).toContain('First line\nSecond line');
    expect(notes[1].textContent?.trim()).toBe('—');
    expect(root.querySelector('.preview-table tbody')?.textContent).toContain('Skipped: Member not found in OSM.');
    expect(fixture.componentInstance.canCommitImport()).toBe(true);

    await fixture.componentInstance.commitImport();
    expect(commit).toHaveBeenCalledWith({ items: [
      { memberId: 'member-1', scoreDate: '2026-12-28T00:00:00Z', reasonId: 'attended', details: 'First line\nSecond line' },
      { memberId: 'member-2', scoreDate: '2026-12-28T00:00:00Z', reasonId: 'attended', details: null }
    ] });
    expect(fixture.componentInstance.managementSuccess()).toContain('2 rows skipped');
  });

  it('previews attendance before confirming and skips previously scored Members', async () => {
    vi.spyOn(api, 'listScoutScores').mockResolvedValue({ items: [], page: 1, pageSize: 15, totalCount: 0 });
    const preview = vi.spyOn(api, 'previewScoutAttendance').mockResolvedValue({
      date: '2026-12-28', revision: 'revision', rows: [
        { memberId: '1', name: 'One', patrolName: 'Foxes', present: true, mark: 'Yes', alreadyScored: false },
        { memberId: '2', name: 'Two', patrolName: 'Foxes', present: false, mark: null, alreadyScored: true },
        { memberId: '3', name: 'Three', patrolName: 'Foxes', present: null, mark: 'Absent', alreadyScored: false },
        { memberId: '4', name: 'Four', patrolName: 'Foxes', present: null, mark: 'No', alreadyScored: false }
      ]
    });
    const commit = vi.spyOn(api, 'commitScoutAttendance').mockResolvedValue({ createdCount: 1, skippedCount: 3 });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    const component = fixture.componentInstance;
    component.page.set('management');
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const buttons = () => [...root.querySelectorAll('button')];
    buttons().find(button => button.textContent?.includes('Upload Scores'))!.click();
    fixture.detectChanges();
    expect(root.querySelector('#import-heading')?.textContent).toContain('Import scores from CSV');
    component.page.set('management');
    fixture.detectChanges();
    buttons().find(button => button.textContent?.includes('Update Attendance'))!.click();
    fixture.detectChanges();
    expect(root.textContent).toContain('No scores are saved until you confirm.');
    expect(root.textContent).toContain('Members marked No or Absent receive no score');
    component.attendanceDate = '2026-12-28';
    await component.previewAttendance();
    fixture.detectChanges();
    expect(preview).toHaveBeenCalledWith('2026-12-28');
    expect(commit).not.toHaveBeenCalled();
    expect(root.textContent).toContain('Already scored — skipped');
    expect(root.textContent).toContain('Absent');
    expect(root.textContent).toContain('No score');
    const noRow = [...root.querySelectorAll('tbody tr')].find(row => row.textContent?.includes('Four'));
    expect(noRow?.textContent).toContain('No');
    expect(noRow?.textContent).toContain('No score');
    expect(root.querySelector('#attendance-heading')?.textContent).toContain('Update Attendance');
    await component.commitAttendance();
    expect(commit).toHaveBeenCalledWith('2026-12-28', 'revision');
    expect(component.managementSuccess()).toContain('1 attendance scores added; 3 skipped.');
    expect(component.page()).toBe('management');
  });

  it('does not enable attendance confirmation when every Member is marked No or Absent', () => {
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    const component = fixture.componentInstance;
    component.page.set('attendance');
    component.attendancePreview.set({
      date: '2026-12-28', revision: 'revision',
      rows: [
        { memberId: '1', name: 'One', patrolName: 'Foxes', present: null, mark: 'No', alreadyScored: false },
        { memberId: '2', name: 'Two', patrolName: 'Foxes', present: null, mark: 'Absent', alreadyScored: false }
      ]
    });
    fixture.detectChanges();
    const button = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')]
      .find(item => item.textContent?.includes('Confirm scores'));
    expect(button?.disabled).toBe(true);
  });

  it('does not commit when every row is skipped or another row has errors', () => {
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    const component = fixture.componentInstance;
    const missing = {
      rowNumber: 2, member: 'Missing Scout', scoreDate: null, reason: '', details: null,
      memberId: null, patrolId: null, patrolName: null, reasonId: null, score: null,
      candidateReasons: [], errors: ['Member did not match an active OSM Member.'], memberNotFound: true
    };
    component.importPreview.set({ rows: [missing] });
    expect(component.canCommitImport()).toBe(false);
    component.importPreview.set({ rows: [
      missing,
      { ...missing, rowNumber: 3, member: 'Ambiguous Scout', memberNotFound: false,
        errors: ['Member matched more than one OSM Member.'] }
    ] });
    expect(component.canCommitImport()).toBe(false);
  });
});
