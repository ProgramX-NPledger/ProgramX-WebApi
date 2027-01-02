import { pageVisits } from './page-visits';

describe('page visit reporting', () => {
  beforeEach(() => window.localStorage.removeItem('programx.accessToken'));
  afterEach(() => {
    window.localStorage.removeItem('programx.accessToken');
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it('sends the signed-in token without accepting a username from the browser', async () => {
    window.localStorage.setItem('programx.accessToken', 'synthetic-token');
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 204 }));

    await pageVisits.record('/scouts', false);

    const options = fetchMock.mock.calls[0][1]!;
    expect(new Headers(options.headers).get('Authorization')).toBe('Bearer synthetic-token');
    expect(JSON.parse(String(options.body))).not.toHaveProperty('username');
  });

  it('does not send an authorization header for guests', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 204 }));
    await pageVisits.record('/scouts', false);
    expect(new Headers(fetchMock.mock.calls[0][1]?.headers).has('Authorization')).toBe(false);
  });

  it('reports the initial document response and all query parameters', async () => {
    vi.spyOn(document, 'referrer', 'get').mockReturnValue('https://source.example/private?token=example');
    vi.stubGlobal('performance', {
      timeOrigin: Date.parse('2026-01-01T00:00:00Z'),
      getEntriesByType: () => [{ requestStart: 10, responseEnd: 35, responseStatus: 200 }]
    });
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 204 }));

    await pageVisits.record('/scouts/upcoming/event/20?app=scouting&service=1stmarown-scouts&x=1&x=2#private', true);

    expect(fetchMock).toHaveBeenCalledOnce();
    const [url, options] = fetchMock.mock.calls[0];
    expect(String(url)).toContain('/api/page-visits');
    expect(JSON.parse(String(options?.body))).toEqual({
      page: '/scouts/upcoming/event/20',
      queryString: '?app=scouting&service=1stmarown-scouts&x=1&x=2',
      navigatedToParentPortal: false,
      referrerOrigin: 'https://source.example',
      statusCode: 200,
      requestStartedAt: '2026-01-01T00:00:00.010Z',
      responseCompletedAt: '2026-01-01T00:00:00.035Z',
      responseDurationMs: 25
    });
  });

  it('flags navigation into Parent Portal', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 204 }));
    await pageVisits.record('/scouts', false, true);
    expect(JSON.parse(String(fetchMock.mock.calls[0][1]?.body))).toMatchObject({ page: '/scouts', navigatedToParentPortal: true });
  });

  it('does not invent a response status or timing for in-app navigation', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 204 }));
    await pageVisits.record('/scout-scores?src=whatsapp', false);
    expect(JSON.parse(String(fetchMock.mock.calls[0][1]?.body))).toMatchObject({
      page: '/scout-scores',
      queryString: '?src=whatsapp',
      referrerOrigin: window.location.origin,
      statusCode: null,
      requestStartedAt: null,
      responseCompletedAt: null,
      responseDurationMs: null
    });
  });

  it('reports a recording failure instead of treating it as success', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 503 }));
    await expect(pageVisits.record('/', false)).rejects.toThrow('Page visit recording failed (503).');
  });
});
