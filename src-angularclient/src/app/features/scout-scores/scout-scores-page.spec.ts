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
      ]
    }],
    patrols: [{
      patrolId: 'patrol-1',
      patrolName: 'Beavers',
      currentTotal: 2,
      weeklyDifference: 1,
      currentWeekScores: [{ date: '2026-12-28T00:00:00Z', score: 1, reason: 'Attended session' }]
    }]
  };

  beforeEach(async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'listScoutScoreTerms').mockResolvedValue(terms);
    vi.spyOn(api, 'getScoutScoreDashboard').mockResolvedValue(dashboard);
    await TestBed.configureTestingModule({ imports: [ScoutScoresPageComponent] }).compileComponents();
  });

  afterEach(() => vi.restoreAllMocks());

  it('renders public Patrol totals without offering management access to guests', async () => {
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('h1')?.textContent).toContain('Scout scores');
    expect(root.textContent).toContain('Beavers');
    expect(root.textContent).toContain('+2');
    expect([...root.querySelectorAll('button')].some(button => button.textContent?.includes('Manage scores'))).toBe(false);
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

  it('shows notes, skips unmatched Members and reports skipped rows when committing', async () => {
    vi.spyOn(api, 'listScoutScores').mockResolvedValue({
      items: [], page: 1, pageSize: 15, totalCount: 0
    });
    const commit = vi.spyOn(api, 'commitScoutScoreImport').mockResolvedValue({ createdCount: 2, skippedCount: 1 });
    const fixture = TestBed.createComponent(ScoutScoresPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();

    fixture.componentInstance.page.set('management');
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
