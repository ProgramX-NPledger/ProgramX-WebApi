import type { ApiClient } from './api-contract';
import { MockApiClient } from './mock-api';

export const api: ApiClient = new MockApiClient();
export type { ApiClient } from './api-contract';
