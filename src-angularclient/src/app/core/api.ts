import type { ApiClient } from './api-contract';
import { LiveApiClient } from './live-api';

export const api: ApiClient = new LiveApiClient();
export type { ApiClient } from './api-contract';
