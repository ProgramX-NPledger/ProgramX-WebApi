import { ApiRequestError } from '../../core/api-contract';

export const parentPortalUrl = 'https://www.onlinescoutmanager.co.uk/main.php';
export const scoutsNewsUrl = 'https://www.scouts.org.uk/news/';

export const bannerSentences = [
  'Get all this and more by logging in to Parent Portal',
  'Tell us when you can help by logging in to Parent Portal',
  'Inbox full? Find our latest communication in Parent Portal',
  'Chat amongst fellow prents and members in Parent Portal'
];

export interface LoadState<T> {
  loading: boolean;
  data: T | null;
  error: string;
  /** Seconds the user must wait before retrying a rate-limited request. */
  retryAfterSeconds: number | null;
}

export function describeError(error: unknown): { message: string; retryAfterSeconds: number | null } {
  if (error instanceof ApiRequestError && error.status === 429) {
    const wait = error.retryAfterSeconds;
    return {
      message: wait
        ? `Scouts content is being requested too often. Please try again in ${wait} seconds.`
        : 'Scouts content is being requested too often. Please try again later.',
      retryAfterSeconds: wait
    };
  }
  return {
    message: error instanceof Error ? error.message : 'Something went wrong. Please try again.',
    retryAfterSeconds: null
  };
}

export function formatSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`;
  }
  return bytes < 1024 * 1024 ? `${Math.round(bytes / 1024)} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}

export function isDeadlineSoon(deadline: string | null, now: Date = new Date()): boolean {
  if (!deadline) {
    return false;
  }
  const date = new Date(`${deadline}T23:59:59`);
  const days = (date.getTime() - now.getTime()) / 86_400_000;
  return days >= 0 && days <= 5;
}

/** Only accept `#rgb`/`#rrggbb` so API-supplied values can never inject style text. */
export function safeColour(value: string | null | undefined, fallback: string): string {
  return value && /^#[0-9a-fA-F]{3}([0-9a-fA-F]{3})?$/.test(value) ? value : fallback;
}
