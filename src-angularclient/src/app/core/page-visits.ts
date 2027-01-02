import { apiBaseUrl, getAccessToken } from './live-api';
import { communicationStatus } from './communication-status';

export const pageVisits = {
  async record(requestedUrl: string, initialNavigation: boolean, navigatedToParentPortal = false): Promise<void> {
    const url = new URL(requestedUrl, window.location.origin);
    const navigation = initialNavigation
      ? performance.getEntriesByType('navigation')[0] as PerformanceNavigationTiming | undefined
      : undefined;
    const hasTiming = navigation !== undefined && navigation.requestStart > 0 && navigation.responseEnd >= navigation.requestStart;
    const referrerUrl = initialNavigation && document.referrer ? new URL(document.referrer) : null;
    const referrer = initialNavigation
      ? (referrerUrl && ['http:', 'https:'].includes(referrerUrl.protocol) ? referrerUrl.origin : null)
      : window.location.origin;
    const stop = communicationStatus.start();
    try {
      const headers = new Headers({ 'Content-Type': 'application/json' });
      const token = getAccessToken();
      if (token) headers.set('Authorization', `Bearer ${token}`);
      const response = await fetch(`${apiBaseUrl}/page-visits`, {
        method: 'POST',
        headers,
        keepalive: true,
        body: JSON.stringify({
          page: url.pathname,
          queryString: url.search,
          navigatedToParentPortal,
          referrerOrigin: referrer,
          statusCode: navigation?.responseStatus || null,
          requestStartedAt: hasTiming ? new Date(performance.timeOrigin + navigation.requestStart).toISOString() : null,
          responseCompletedAt: hasTiming ? new Date(performance.timeOrigin + navigation.responseEnd).toISOString() : null,
          responseDurationMs: hasTiming ? navigation.responseEnd - navigation.requestStart : null
        })
      });
      await response.body?.cancel();
      if (!response.ok) throw new Error(`Page visit recording failed (${response.status}).`);
    } finally {
      stop();
    }
  }
};
