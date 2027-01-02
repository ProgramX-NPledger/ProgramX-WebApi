import { TestBed } from '@angular/core/testing';
import { api } from '../../core/api';
import { ScoutRequestsPageComponent } from './scout-requests-page';

describe('ScoutRequestsPageComponent', () => {
  beforeEach(() => {
    vi.spyOn(api, 'listScoutScoreTerms').mockResolvedValue([
      { id: 'term-1', name: 'Autumn', startDate: '2026-09-01', endDate: '2026-12-31', isCurrent: true }
    ]);
    vi.spyOn(api, 'getScoutRequestSummary').mockResolvedValue({
      startDate: '2026-09-01',
      endDate: '2026-12-31',
      days: [{ date: '2026-09-01', visits: 3, parentPortalVisits: 1 }],
      sources: [
        { source: 'whatsapp', type: 'vanilla', count: 2 },
        { source: 'whatsapp', type: null, count: 1 }
      ]
    });
    vi.spyOn(api, 'listScoutRequests').mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 45 });
  });

  afterEach(() => vi.restoreAllMocks());

  it('stacks types within each source and returns to the first page when sorting', async () => {
    const fixture = TestBed.createComponent(ScoutRequestsPageComponent);
    fixture.detectChanges();
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
    const element: HTMLElement = fixture.nativeElement;

    expect(element.querySelectorAll('.source-chart rect')).toHaveLength(2);
    expect(element.textContent).toContain('Page 1 of 3');

    fixture.componentInstance.changePage(3);
    fixture.componentInstance.sort('source');
    expect(api.listScoutRequests).toHaveBeenLastCalledWith(
      expect.objectContaining({ termId: 'term-1', page: 1, sortBy: 'source', sortDirection: 'asc' }));
  });

  it('displays and filters recorded usernames', async () => {
    vi.mocked(api.listScoutRequests).mockResolvedValue({
      items: [{ id: 1, recordedAt: '2026-09-01T10:00:00Z', page: '/scouts/messages', username: 'leader',
        source: null, type: null, parentPortal: false, referrer: null, statusCode: null, durationMs: null, browser: '' }],
      page: 1, pageSize: 20, totalCount: 1
    });
    const fixture = TestBed.createComponent(ScoutRequestsPageComponent);
    fixture.detectChanges();
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('tbody')?.textContent).toContain('leader');
    fixture.componentInstance.filters.username = 'leader';
    fixture.componentInstance.sort('username');
    expect(api.listScoutRequests).toHaveBeenLastCalledWith(expect.objectContaining({ username: 'leader', sortBy: 'username' }));
  });
});
