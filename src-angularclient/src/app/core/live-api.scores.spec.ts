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
});
