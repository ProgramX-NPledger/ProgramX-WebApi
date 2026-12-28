import { LiveApiClient } from './live-api';

describe('LiveApiClient scout score CSV preview', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('leaves multipart content type and boundary generation to the browser', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify({ rows: [] }), {
      status: 200,
      headers: { 'Content-Type': 'application/json' }
    }));
    vi.stubGlobal('fetch', fetchMock);
    const file = new File(['Date,Member,Reason,Notes'], 'scores.csv', { type: 'text/csv' });

    await new LiveApiClient().previewScoutScoreImport(file);

    const request = fetchMock.mock.calls[0][1] as RequestInit;
    expect(request.body).toBeInstanceOf(FormData);
    expect(new Headers(request.headers).has('Content-Type')).toBe(false);
  });

  it('retains the missing Member flag and commit skip count', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify({ rows: [{
        rowNumber: 2, member: 'Missing Scout', scoreDate: null, reason: 'Won game',
        details: null, memberId: null, patrolId: null, patrolName: null, reasonId: null,
        score: null, candidateReasons: [], errors: ['Member not found'], memberNotFound: true
      }] }), { status: 200, headers: { 'Content-Type': 'application/json' } }))
      .mockResolvedValueOnce(new Response(JSON.stringify({ createdCount: 1, skippedCount: 1 }),
        { status: 201, headers: { 'Content-Type': 'application/json' } }));
    vi.stubGlobal('fetch', fetchMock);
    const client = new LiveApiClient();

    const preview = await client.previewScoutScoreImport(new File(['csv'], 'scores.csv'));
    const result = await client.commitScoutScoreImport({ items: [] });

    expect(preview.rows[0].memberNotFound).toBe(true);
    expect(result).toEqual({ createdCount: 1, skippedCount: 1 });
  });

  it('parses Patrol-relative weeks and previous week activity from the public dashboard', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({
      termId: 'term-1', termName: 'Winter term',
      startDate: '2026-12-01T00:00:00Z', endDate: '2026-12-31T00:00:00Z',
      series: [{
        patrolId: '1', patrolName: 'Wolves',
        points: [{ date: '2026-12-01T00:00:00Z', total: 0 }, { date: '2026-12-15T00:00:00Z', total: 1 }],
        observedPoints: [{ date: '2026-12-15T00:00:00Z', total: 1 }]
      }], patrols: [{
        patrolId: '1', patrolName: 'Wolves', currentTotal: 2, weeklyDifference: null, currentWeekScores: [],
        latestScoringWeek: {
          startDate: '2026-12-14T00:00:00Z', endDate: '2026-12-20T00:00:00Z',
          previousStartDate: '2026-12-07T00:00:00Z', previousEndDate: '2026-12-13T00:00:00Z',
          difference: 1, scores: [{ date: '2026-12-15T00:00:00Z', reason: 'Won game', score: 1 }]
        }
      }],
      previousWeekActivity: [{ date: '2026-12-13T00:00:00Z', patrolName: 'Wolves', reason: 'Won game', score: 1 }],
      activityWeek: {
        isCurrentWeek: true, startDate: '2026-12-14T00:00:00Z', endDate: '2026-12-20T00:00:00Z',
        scores: [{ date: '2026-12-15T00:00:00Z', patrolName: 'Wolves', reason: 'Won game', score: 1 }]
      },
      undisplayedWeeks: { count: 2, mostRecentDisplayedWeekStart: '2026-12-14T00:00:00Z', mostRecentDisplayedWeekEnd: '2026-12-20T00:00:00Z' }
    }), { status: 200, headers: { 'Content-Type': 'application/json' } })));

    const dashboard = await new LiveApiClient().getScoutScoreDashboard('term-1');

    expect(dashboard.patrols[0].latestScoringWeek?.previousStartDate).toBe('2026-12-07T00:00:00Z');
    expect(dashboard.patrols[0].latestScoringWeek?.scores[0].date).toBe('2026-12-15T00:00:00Z');
    expect(dashboard.series[0].observedPoints).toEqual([{ date: '2026-12-15T00:00:00Z', total: 1 }]);
    expect(dashboard.undisplayedWeeks?.count).toBe(2);
    expect(dashboard.previousWeekActivity).toEqual([
      { date: '2026-12-13T00:00:00Z', patrolName: 'Wolves', reason: 'Won game', score: 1 }
    ]);
    expect(dashboard.activityWeek).toEqual({
      isCurrentWeek: true, startDate: '2026-12-14T00:00:00Z', endDate: '2026-12-20T00:00:00Z',
      scores: [{ date: '2026-12-15T00:00:00Z', patrolName: 'Wolves', reason: 'Won game', score: 1 }]
    });
  });

  it('keeps older dashboard responses usable while rejecting partially missing activity data', async () => {
    const dashboard = {
      termId: 'term-1', termName: 'Winter term',
      startDate: '2026-12-01T00:00:00Z', endDate: '2026-12-31T00:00:00Z',
      series: [{ patrolId: '1', patrolName: 'Wolves', points: [] }], patrols: []
    };
    const response = (value: object) => new Response(JSON.stringify(value),
      { status: 200, headers: { 'Content-Type': 'application/json' } });
    vi.stubGlobal('fetch', vi.fn()
      .mockResolvedValueOnce(response(dashboard))
      .mockResolvedValueOnce(response({ ...dashboard, previousWeekActivity: null }))
      .mockResolvedValueOnce(response({ ...dashboard, activityWeek: { isCurrentWeek: true, startDate: null, endDate: null } }))
      .mockResolvedValueOnce(response({ ...dashboard, undisplayedWeeks: { count: -1 } })));
    const client = new LiveApiClient();

    const oldDashboard = await client.getScoutScoreDashboard();
    expect(oldDashboard.previousWeekActivity).toBeNull();
    expect(oldDashboard.series[0].observedPoints).toBeNull();
    expect(oldDashboard.undisplayedWeeks).toBeNull();
    await expect(client.getScoutScoreDashboard()).rejects.toThrow('Invalid previous week activity response.');
    await expect(client.getScoutScoreDashboard()).rejects.toThrow('Invalid activity week scores response.');
    await expect(client.getScoutScoreDashboard()).rejects.toThrow('Invalid undisplayed week count response.');
  });
});
