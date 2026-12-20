import {
  ApiRequestError,
  type Account,
  type AccountStatus,
  type ApiClient,
  type CreateAccountRequest,
  type HealthResponse,
  type HomeResponse,
  type ServiceAudience,
  type ServiceEntry,
  type SignInRequest,
  type UserIdentity,
  type UserRole,
  type ScoutsActivity,
  type ScoutsActivityPage,
  type ScoutsActivityQuery,
  type ScoutsActivityType,
  type ScoutsFeeds
} from './api-contract';

const apiBaseUrl = '/api';
const accessTokenStorageKey = 'programx.accessToken';

interface AccountDto {
  id: string;
  username: string;
  email: string;
  role: UserRole;
  status: AccountStatus;
}

interface ServiceDto {
  id: string;
  name: string;
  friendlyName: string;
  iconUrl: string;
  primaryThemeColor: string;
  displayOrder: number;
  audience: string;
  status: 'Available' | 'Restricted';
}

interface HomeDto {
  username: string;
  email: string;
  role: UserRole;
  services: ServiceDto[];
}

interface SignInDto extends UserIdentity {
  accessToken: string;
}

function asRecord(value: unknown, label: string): Record<string, unknown> {
  if (typeof value !== 'object' || value === null || Array.isArray(value)) {
    throw new Error(`Invalid ${label} response.`);
  }
  const record: Record<string, unknown> = {};
  for (const [key, entry] of Object.entries(value)) {
    record[key] = entry;
  }
  return record;
}

function asString(value: unknown, label: string): string {
  if (typeof value !== 'string') {
    throw new Error(`Invalid ${label} response.`);
  }
  return value;
}

function asNumber(value: unknown, label: string): number {
  if (typeof value !== 'number' || !Number.isFinite(value)) {
    throw new Error(`Invalid ${label} response.`);
  }
  return value;
}

function asArray(value: unknown, label: string): unknown[] {
  if (!Array.isArray(value)) {
    throw new Error(`Invalid ${label} response.`);
  }
  return value;
}

function asRole(value: unknown): UserRole {
  if (value === 'normal' || value === 'admin') {
    return value;
  }
  throw new Error('Invalid role in API response.');
}

function parseAccount(value: unknown): AccountDto {
  const account = asRecord(value, 'account');
  const status = asString(account['status'], 'account status');
  if (status !== 'Active' && status !== 'Suspended') {
    throw new Error('Invalid account status in API response.');
  }
  return {
    id: asString(account['id'], 'account id'),
    username: asString(account['username'], 'account username'),
    email: asString(account['email'], 'account email'),
    role: asRole(account['role']),
    status
  };
}

function parseService(value: unknown): ServiceDto {
  const service = asRecord(value, 'service');
  const status = asString(service['status'], 'service status');
  if (status !== 'Available' && status !== 'Restricted') {
    throw new Error('Invalid service status in API response.');
  }
  return {
    id: asString(service['id'], 'service id'),
    name: asString(service['name'], 'service name'),
    friendlyName: asString(service['friendlyName'], 'service friendly name'),
    iconUrl: asString(service['iconUrl'], 'service icon URL'),
    primaryThemeColor: asString(service['primaryThemeColor'], 'service theme color'),
    displayOrder: asNumber(service['displayOrder'], 'service display order'),
    audience: asString(service['audience'], 'service audience'),
    status
  };
}

function parseHome(value: unknown): HomeDto {
  const home = asRecord(value, 'home');
  return {
    username: asString(home['username'], 'home username'),
    email: asString(home['email'], 'home email'),
    role: asRole(home['role']),
    services: asArray(home['services'], 'home services').map(parseService)
  };
}

function parseSignIn(value: unknown): SignInDto {
  const result = asRecord(value, 'sign-in');
  return {
    accessToken: asString(result['accessToken'], 'access token'),
    username: asString(result['username'], 'username'),
    email: asString(result['email'], 'email'),
    role: asRole(result['role'])
  };
}

function optionalString(value: unknown): string | null {
  return typeof value === 'string' ? value : null;
}

function optionalBoolean(value: unknown): boolean | null {
  return typeof value === 'boolean' ? value : null;
}

function parseActivity(value: unknown): ScoutsActivity {
  const activity = asRecord(value, 'activity');
  const type = asString(activity['type'], 'activity');
  if (type !== 'meeting' && type !== 'event') {
    throw new Error('Invalid activity response.');
  }
  return {
    id: asString(activity['id'], 'activity'),
    type,
    title: asString(activity['title'], 'activity'),
    description: optionalString(activity['description']),
    startsAt: asString(activity['startsAt'], 'activity'),
    endsAt: optionalString(activity['endsAt']),
    backgroundColor: optionalString(activity['backgroundColor']),
    locationAvailable: optionalBoolean(activity['locationAvailable']),
    kitListName: optionalString(activity['kitListName']),
    confirmationDeadline: optionalString(activity['confirmationDeadline']),
    needsHelpers: optionalBoolean(activity['needsHelpers']),
    atHomeEnabled: optionalBoolean(activity['atHomeEnabled']),
    attachments: asArray(activity['attachments'] ?? [], 'activity').map((entry) => {
      const attachment = asRecord(entry, 'attachment');
      return {
        id: asString(attachment['id'], 'attachment'),
        name: asString(attachment['name'], 'attachment'),
        contentType: asString(attachment['contentType'], 'attachment'),
        sizeBytes: asNumber(attachment['sizeBytes'], 'attachment')
      };
    }),
    parentPortalUrl: asString(activity['parentPortalUrl'], 'activity')
  };
}

export class LiveApiClient implements ApiClient {
  async getHealth(): Promise<HealthResponse> {
    const health = asRecord(await this.request('/health'), 'health');
    const rawServices = asRecord(health['services'], 'health services');
    const services: Record<string, string> = {};
    for (const [service, value] of Object.entries(rawServices)) {
      services[service] = asString(value, `health service ${service}`);
    }
    return { status: asString(health['status'], 'health status'), services };
  }

  async getCurrentUser(): Promise<UserIdentity | null> {
    if (!this.getAccessToken()) {
      return null;
    }

    try {
      const home = parseHome(await this.request('/home'));
      return { username: home.username, email: home.email, role: home.role };
    } catch (error) {
      if (error instanceof ApiRequestError && error.status === 401) {
        return null;
      }
      throw error;
    }
  }

  async signIn(request: SignInRequest): Promise<UserIdentity> {
    const result = parseSignIn(await this.request('/auth/sign-in', {
      method: 'POST',
      body: JSON.stringify(request)
    }));
    window.localStorage.setItem(accessTokenStorageKey, result.accessToken);
    return { username: result.username, email: result.email, role: result.role };
  }

  async signOut(): Promise<void> {
    if (!this.getAccessToken()) {
      return;
    }
    try {
      await this.request('/auth/sign-out', { method: 'POST' });
    } finally {
      window.localStorage.removeItem(accessTokenStorageKey);
    }
  }

  async getHome(): Promise<HomeResponse> {
    const home = parseHome(await this.request('/home'));
    return {
      user: { username: home.username, email: home.email, role: home.role },
      context: 'NPL District',
      services: home.services.map((service) => ({
        id: service.id,
        name: service.name,
        friendlyName: service.friendlyName,
        status: service.status
      }))
    };
  }

  async listAccounts(): Promise<Account[]> {
    const result = asRecord(await this.request('/admin/accounts'), 'accounts');
    return asArray(result['accounts'], 'accounts').map((account) => this.toAccount(parseAccount(account)));
  }

  async provisionAccount(request: CreateAccountRequest): Promise<Account> {
    const result = asRecord(await this.request('/admin/accounts', {
      method: 'POST',
      body: JSON.stringify(request)
    }), 'provision account');
    return this.toAccount(parseAccount(result['account']));
  }

  async updateAccountRole(id: string, role: UserRole): Promise<Account> {
    const result = asRecord(await this.request(`/admin/accounts/${encodeURIComponent(id)}/role`, {
      method: 'PATCH',
      body: JSON.stringify({ role })
    }), 'update account role');
    return this.toAccount(parseAccount(result['account']));
  }

  async updateAccountStatus(id: string, status: AccountStatus): Promise<Account> {
    const result = asRecord(await this.request(`/admin/accounts/${encodeURIComponent(id)}/status`, {
      method: 'PATCH',
      body: JSON.stringify({ status })
    }), 'update account status');
    return this.toAccount(parseAccount(result['account']));
  }

  async listServices(): Promise<ServiceEntry[]> {
    const result = asRecord(await this.request('/admin/services'), 'services');
    return asArray(result['services'], 'services').map((service) => this.toService(parseService(service)));
  }

  async updateService(
    id: string,
    update: Pick<ServiceEntry, 'name' | 'displayOrder' | 'audience'>
  ): Promise<ServiceEntry> {
    const result = asRecord(await this.request(`/admin/services/${encodeURIComponent(id)}`, {
      method: 'PUT',
      body: JSON.stringify({
        name: update.name,
        displayOrder: update.displayOrder,
        audience: this.toApiAudience(update.audience)
      })
    }), 'update service');
    return this.toService(parseService(result['service']));
  }

  async getScoutsActivities(query: ScoutsActivityQuery = {}): Promise<ScoutsActivityPage> {
    const params = new URLSearchParams();
    if (query.offset !== undefined) {
      params.set('offset', String(query.offset));
    }
    if (query.limit !== undefined) {
      params.set('limit', String(query.limit));
    }
    const suffix = params.size > 0 ? `?${params.toString()}` : '';
    const page = asRecord(await this.request(`/scouts/activities${suffix}`), 'activities');
    return {
      items: asArray(page['items'], 'activities').map((item) => parseActivity(item)),
      offset: asNumber(page['offset'], 'activities'),
      limit: asNumber(page['limit'], 'activities'),
      hasMore: page['hasMore'] === true
    };
  }

  async getScoutsActivity(type: ScoutsActivityType, id: string): Promise<ScoutsActivity> {
    return parseActivity(await this.request(`/scouts/activities/${encodeURIComponent(type)}/${encodeURIComponent(id)}`));
  }

  async getScoutsFeeds(): Promise<ScoutsFeeds> {
    const feeds = asRecord(await this.request('/scouts/feeds'), 'feeds');
    return {
      items: asArray(feeds['items'], 'feeds').map((value) => {
        const item = asRecord(value, 'feed item');
        return {
          title: asString(item['title'], 'feed item'),
          url: asString(item['url'], 'feed item'),
          publishedAt: optionalString(item['publishedAt']),
          summary: optionalString(item['summary']),
          source: asString(item['source'], 'feed item'),
          pillColour: asString(item['pillColour'], 'feed item')
        };
      }),
      unavailableSources: asArray(feeds['unavailableSources'] ?? [], 'feeds').map((source) => asString(source, 'feeds'))
    };
  }

  scoutsAttachmentUrl(type: ScoutsActivityType, id: string, attachmentId: string): string {
    return `${apiBaseUrl}/scouts/activities/${encodeURIComponent(type)}/${encodeURIComponent(id)}/attachments/${encodeURIComponent(attachmentId)}`;
  }

  private async request(path: string, init: RequestInit = {}): Promise<unknown> {
    const headers = new Headers(init.headers);
    headers.set('Accept', 'application/json');
    if (init.body !== undefined) {
      headers.set('Content-Type', 'application/json');
    }

    const token = this.getAccessToken();
    if (token) {
      headers.set('Authorization', `Bearer ${token}`);
    }

    const response = await fetch(`${apiBaseUrl}${path}`, { ...init, headers });
    if (!response.ok) {
      const errorBody: unknown = await response.json().catch(() => null);
      const envelope = typeof errorBody === 'object' && errorBody !== null
        ? asRecord(errorBody, 'error envelope')
        : {};
      const error = typeof envelope['error'] === 'object' && envelope['error'] !== null
        ? asRecord(envelope['error'], 'error details')
        : {};
      const message = typeof error['message'] === 'string'
        ? error['message']
        : `Request failed (${response.status}).`;
      if (response.status === 401) {
        window.localStorage.removeItem(accessTokenStorageKey);
      }
      const retryAfter = Number(response.headers.get('Retry-After'));
      throw new ApiRequestError(
        message,
        response.status,
        response.status === 429 && Number.isFinite(retryAfter) && retryAfter > 0 ? Math.ceil(retryAfter) : null
      );
    }

    if (response.status === 204) {
      return undefined;
    }
    return await response.json();
  }

  private getAccessToken(): string | null {
    return window.localStorage.getItem(accessTokenStorageKey);
  }

  private toAccount(account: AccountDto): Account {
    return {
      id: account.id,
      username: account.username,
      email: account.email,
      role: account.role,
      status: account.status
    };
  }

  private toService(service: ServiceDto): ServiceEntry {
    return {
      id: service.id,
      name: service.friendlyName,
      displayOrder: service.displayOrder,
      audience: this.fromApiAudience(service.audience),
      status: service.status
    };
  }

  private fromApiAudience(audience: string): ServiceAudience {
    switch (audience) {
      case 'All':
      case 'All users':
        return 'All users';
      case 'Normal':
      case 'Normal users':
        return 'Normal users';
      case 'Administrators':
        return 'Administrators';
      default:
        throw new Error(`Unsupported service audience: ${audience}`);
    }
  }

  private toApiAudience(audience: ServiceAudience): string {
    switch (audience) {
      case 'All users':
        return 'All';
      case 'Normal users':
        return 'Normal';
      case 'Administrators':
        return 'Administrators';
    }
  }
}
