import { apiBaseUrl } from './live-api';

export const pageVisits = {
  async record(requestedUrl: string, initialNavigation: boolean): Promise<void> {
    const url = new URL(requestedUrl, window.location.origin);
    const navigation = initialNavigation
      ? performance.getEntriesByType('navigation')[0] as PerformanceNavigationTiming | undefined
      : undefined;
    const hasTiming = navigation !== undefined && navigation.requestStart > 0 && navigation.responseEnd >= navigation.requestStart;
    const referrerUrl = initialNavigation && document.referrer ? new URL(document.referrer) : null;
    const referrer = initialNavigation
      ? (referrerUrl && ['http:', 'https:'].includes(referrerUrl.protocol) ? referrerUrl.origin : null)
      : window.location.origin;
    const response = await fetch(`${apiBaseUrl}/page-visits`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      keepalive: true,
      body: JSON.stringify({
        page: url.pathname,
        queryString: url.search,
        referrerOrigin: referrer,
        statusCode: navigation?.responseStatus || null,
        requestStartedAt: hasTiming ? new Date(performance.timeOrigin + navigation.requestStart).toISOString() : null,
        responseCompletedAt: hasTiming ? new Date(performance.timeOrigin + navigation.responseEnd).toISOString() : null,
        responseDurationMs: hasTiming ? navigation.responseEnd - navigation.requestStart : null
      })
    });
    if (!response.ok) throw new Error(`Page visit recording failed (${response.status}).`);
  }
};
