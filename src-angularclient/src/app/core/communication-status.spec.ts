import { CommunicationStatus, communicationStatus } from './communication-status';
import { LiveApiClient } from './live-api';

describe('communication status', () => {
  beforeEach(() => {
    window.localStorage.removeItem('programx.lastSlowLoadingMessage');
    vi.useFakeTimers();
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
    window.localStorage.removeItem('programx.lastSlowLoadingMessage');
  });

  it('does not show for a fast request and resets the delay for a later request', async () => {
    const status = new CommunicationStatus();
    const stop = status.start();
    await vi.advanceTimersByTimeAsync(4999);
    expect(status.visible()).toBe(false);
    stop();
    await vi.advanceTimersByTimeAsync(0);
    await vi.advanceTimersByTimeAsync(10000);
    expect(status.visible()).toBe(false);

    const stopLater = status.start();
    await vi.advanceTimersByTimeAsync(4999);
    expect(status.visible()).toBe(false);
    await vi.advanceTimersByTimeAsync(1);
    expect(status.visible()).toBe(true);
    stopLater();
    await vi.advanceTimersByTimeAsync(0);
    expect(status.visible()).toBe(false);
  });

  it('keeps one message until all overlapping requests finish', async () => {
    const status = new CommunicationStatus();
    vi.spyOn(Math, 'random').mockReturnValue(0.25);
    const first = status.start();
    await vi.advanceTimersByTimeAsync(3000);
    const second = status.start();
    await vi.advanceTimersByTimeAsync(2000);
    expect(status.visible()).toBe(true);
    expect(status.message()).toBe("It's slower than we'd like, but we're getting there ...");
    first();
    first();
    await vi.advanceTimersByTimeAsync(100);
    expect(status.visible()).toBe(true);
    expect(status.message()).toBe("It's slower than we'd like, but we're getting there ...");
    second();
    await vi.advanceTimersByTimeAsync(0);
    expect(status.visible()).toBe(false);
  });

  it('can select the rabbit-hole message', async () => {
    vi.spyOn(Math, 'random').mockReturnValue(0.99);
    const status = new CommunicationStatus();
    const stop = status.start();
    await vi.advanceTimersByTimeAsync(5000);
    expect(status.message()).toBe('Finding how deep the rabbit-hole goes ...');
    stop();
    await vi.advanceTimersByTimeAsync(0);
  });

  it('avoids repeating a message, including after a page reload', async () => {
    vi.spyOn(Math, 'random').mockReturnValue(0);
    const status = new CommunicationStatus();
    const first = status.start();
    await vi.advanceTimersByTimeAsync(5000);
    const firstMessage = status.message();
    first();
    await vi.advanceTimersByTimeAsync(0);

    const second = status.start();
    await vi.advanceTimersByTimeAsync(5000);
    const secondMessage = status.message();
    expect(secondMessage).not.toBe(firstMessage);
    second();
    await vi.advanceTimersByTimeAsync(0);

    const reloaded = new CommunicationStatus();
    const third = reloaded.start();
    await vi.advanceTimersByTimeAsync(5000);
    expect(reloaded.message()).not.toBe(secondMessage);
    third();
    await vi.advanceTimersByTimeAsync(0);
  });

  it('avoids repeats in memory if browser storage is unavailable', async () => {
    vi.spyOn(Math, 'random').mockReturnValue(0);
    vi.spyOn(window.localStorage, 'getItem').mockImplementation(() => { throw new Error('Storage unavailable'); });
    vi.spyOn(window.localStorage, 'setItem').mockImplementation(() => { throw new Error('Storage unavailable'); });
    vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const status = new CommunicationStatus();
    const first = status.start();
    await vi.advanceTimersByTimeAsync(5000);
    const firstMessage = status.message();
    first();
    await vi.advanceTimersByTimeAsync(0);
    const second = status.start();
    await vi.advanceTimersByTimeAsync(5000);
    expect(status.message()).not.toBe(firstMessage);
    second();
    await vi.advanceTimersByTimeAsync(0);
  });

  it('preserves the delay when a request immediately hands off to another', async () => {
    const status = new CommunicationStatus();
    const first = status.start();
    await vi.advanceTimersByTimeAsync(4000);
    first();
    const second = status.start();
    await vi.advanceTimersByTimeAsync(1000);
    expect(status.visible()).toBe(true);
    second();
    await vi.advanceTimersByTimeAsync(0);
    expect(status.visible()).toBe(false);
  });

  it('tracks a streamed response until its body finishes', async () => {
    let stream!: ReadableStreamDefaultController<Uint8Array>;
    const body = new ReadableStream<Uint8Array>({ start(controller) { stream = controller; } });
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(body, { status: 200 }));
    const request = new LiveApiClient().listDashboardActivityExtras(() => undefined);
    await vi.advanceTimersByTimeAsync(5000);
    expect(communicationStatus.visible()).toBe(true);
    stream.close();
    await request;
    await vi.advanceTimersByTimeAsync(0);
    expect(communicationStatus.visible()).toBe(false);
  });

  it('continues timing from the activity list into the extras stream', async () => {
    let respond!: (response: Response) => void;
    let stream!: ReadableStreamDefaultController<Uint8Array>;
    const body = new ReadableStream<Uint8Array>({ start(controller) { stream = controller; } });
    const fetchMock = vi.spyOn(globalThis, 'fetch')
      .mockImplementationOnce(() => new Promise(resolve => { respond = resolve; }))
      .mockResolvedValueOnce(new Response(body, { status: 200 }));
    const client = new LiveApiClient();
    const request = (async () => {
      await client.listUpcomingScoutsActivities();
      await client.listDashboardActivityExtras(() => undefined);
    })();
    await vi.advanceTimersByTimeAsync(4000);
    respond(new Response('[]', { status: 200 }));
    await vi.advanceTimersByTimeAsync(0);
    expect(fetchMock).toHaveBeenCalledTimes(2);
    await vi.advanceTimersByTimeAsync(1000);
    expect(communicationStatus.visible()).toBe(true);
    stream.close();
    await request;
    await vi.advanceTimersByTimeAsync(0);
    expect(communicationStatus.visible()).toBe(false);
  });

  it('tracks ordinary response bodies and clears on failure', async () => {
    let stream!: ReadableStreamDefaultController<Uint8Array>;
    const body = new ReadableStream<Uint8Array>({ start(controller) { stream = controller; } });
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(body, { status: 200 }));
    const request = new LiveApiClient().listScoutsFiles();
    await vi.advanceTimersByTimeAsync(5000);
    expect(communicationStatus.visible()).toBe(true);
    stream.error(new Error('Connection lost'));
    await expect(request).rejects.toThrow('Connection lost');
    await vi.advanceTimersByTimeAsync(0);
    expect(communicationStatus.visible()).toBe(false);
  });

  it('clears a pending stream when its request is aborted', async () => {
    const controller = new AbortController();
    vi.spyOn(globalThis, 'fetch').mockImplementation((_url, init) => new Promise((_resolve, reject) => {
      init?.signal?.addEventListener('abort', () => reject(new DOMException('Aborted', 'AbortError')));
    }));
    const request = new LiveApiClient().listDashboardActivityExtras(() => undefined, controller.signal);
    await vi.advanceTimersByTimeAsync(5000);
    expect(communicationStatus.visible()).toBe(true);
    controller.abort();
    await expect(request).rejects.toMatchObject({ name: 'AbortError' });
    await vi.advanceTimersByTimeAsync(0);
    expect(communicationStatus.visible()).toBe(false);
  });
});
