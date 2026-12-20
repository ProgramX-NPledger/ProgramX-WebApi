import { isDevMode } from '@angular/core';
import type {
  Account,
  AccountStatus,
  ApiClient,
  CreateAccountRequest,
  HealthResponse,
  HomeResponse,
  PreviewDataState,
  ServiceEntry,
  SignInRequest,
  UserIdentity,
  UserRole
} from './api-contract';

const knownPreviewStates: PreviewDataState[] = ['data', 'loading', 'empty', 'error'];
const identityStorageKey = 'programx.identity';
const previewStorageKey = 'previewState';
const demoPassword = 'SecurePassword';

const sampleAccounts: Account[] = [
  { id: 'account-alex', username: 'alex.harrison', email: 'alex.harrison@example.org', role: 'normal', status: 'Active' },
  { id: 'account-rebecca', username: 'rebecca.owen', email: 'rebecca.owen@example.org', role: 'normal', status: 'Suspended' },
  { id: 'account-james', username: 'james.price', email: 'james.price@example.org', role: 'admin', status: 'Active' }
];

const sampleServices: ServiceEntry[] = [
  { id: 'home', name: 'Home', displayOrder: 1, audience: 'All users', status: 'Available' },
  { id: 'scout-programme', name: 'Scout Programme', displayOrder: 2, audience: 'Normal users', status: 'Available' },
  { id: 'training-record', name: 'Training Record', displayOrder: 3, audience: 'Administrators', status: 'Restricted' }
];

const sampleOwners: Record<string, string> = {
  home: 'ProgramX Platform',
  'scout-programme': 'Local District',
  'training-record': 'Volunteer Development'
};

function isPreviewDataState(value: string | null): value is PreviewDataState {
  return value !== null && knownPreviewStates.includes(value as PreviewDataState);
}

function readPreviewState(): PreviewDataState {
  if (!isDevMode()) {
    return 'data';
  }
  const queryValue = new URLSearchParams(window.location.search).get('previewState');
  if (isPreviewDataState(queryValue)) {
    return queryValue;
  }
  const storedValue = window.localStorage.getItem(previewStorageKey);
  return isPreviewDataState(storedValue) ? storedValue : 'data';
}

function readIdentity(): UserIdentity | null {
  const stored = window.localStorage.getItem(identityStorageKey);
  if (stored) {
    try {
      return JSON.parse(stored) as UserIdentity;
    } catch {
      window.localStorage.removeItem(identityStorageKey);
    }
  }
  const seededIdentity: UserIdentity = {
    username: 'alex.harrison',
    email: 'alex.harrison@example.org',
    role: 'normal'
  };
  window.localStorage.setItem(identityStorageKey, JSON.stringify(seededIdentity));
  return seededIdentity;
}

function toIdentity(account: Account): UserIdentity {
  return { username: account.username, email: account.email, role: account.role };
}

export class MockApiClient implements ApiClient {
  private readonly accounts = sampleAccounts.map((account) => ({ ...account }));
  private readonly services = sampleServices.map((service) => ({ ...service }));
  private readonly passwords = new Map<string, string>([
    ['alex.harrison', demoPassword],
    ['rebecca.owen', demoPassword],
    ['james.price', demoPassword]
  ]);
  private identity: UserIdentity | null;
  readonly previewState: PreviewDataState;

  constructor() {
    this.previewState = readPreviewState();
    this.identity = readIdentity();
  }

  setPreviewState(state: PreviewDataState): void {
    if (isDevMode()) {
      window.localStorage.setItem(previewStorageKey, state);
      const currentUrl = new URL(window.location.href);
      currentUrl.searchParams.set('previewState', state);
      window.history.replaceState({}, '', currentUrl);
    }
  }

  async getHealth(): Promise<HealthResponse> {
    await this.beforeRequest();
    return {
      status: 'Healthy',
      services: { identity: 'Healthy', catalog: 'Healthy' }
    };
  }

  async getCurrentUser(): Promise<UserIdentity | null> {
    await this.beforeRequest();
    return this.identity ? { ...this.identity } : null;
  }

  async signIn(request: SignInRequest): Promise<UserIdentity> {
    await this.beforeRequest();
    const account = this.accounts.find((entry) => entry.username === request.username);
    if (!account || account.status !== 'Active' || this.passwords.get(request.username) !== request.password) {
      throw new Error('The username or password is incorrect.');
    }
    this.identity = toIdentity(account);
    window.localStorage.setItem(identityStorageKey, JSON.stringify(this.identity));
    return { ...this.identity };
  }

  async signOut(): Promise<void> {
    await this.beforeRequest();
    this.identity = null;
    window.localStorage.removeItem(identityStorageKey);
  }

  async getHome(): Promise<HomeResponse> {
    await this.beforeRequest();
    const services = this.previewState === 'empty'
      ? []
      : this.services
        .slice()
        .sort((left, right) => left.displayOrder - right.displayOrder)
        .map((service) => ({
          id: service.id,
          name: service.name,
          owner: sampleOwners[service.id] ?? 'ProgramX Platform',
          status: service.status
        }));
    return {
      user: this.identity ? { ...this.identity } : null,
      context: 'NPL District',
      services
    };
  }

  async listAccounts(): Promise<Account[]> {
    await this.beforeRequest();
    this.requireAdministrator();
    return this.previewState === 'empty' ? [] : this.accounts.map((account) => ({ ...account }));
  }

  async provisionAccount(request: CreateAccountRequest): Promise<Account> {
    await this.beforeRequest();
    this.requireAdministrator();
    return this.addAccount(request);
  }

  async createAccount(request: CreateAccountRequest): Promise<Account> {
    await this.beforeRequest();
    return this.addAccount(request);
  }

  private addAccount(request: CreateAccountRequest): Account {
    if (this.accounts.some((account) => account.username === request.username || account.email === request.email)) {
      throw new Error('An account with this username or email already exists.');
    }
    const account: Account = {
      id: `account-${crypto.randomUUID()}`,
      username: request.username,
      email: request.email,
      role: 'normal',
      status: 'Active'
    };
    this.accounts.push(account);
    this.passwords.set(request.username, request.password);
    return { ...account };
  }

  async updateAccountRole(id: string, role: UserRole): Promise<Account> {
    await this.beforeRequest();
    this.requireAdministrator();
    const account = this.findAccount(id);
    account.role = role;
    return { ...account };
  }

  async updateAccountStatus(id: string, status: AccountStatus): Promise<Account> {
    await this.beforeRequest();
    this.requireAdministrator();
    const account = this.findAccount(id);
    account.status = status;
    return { ...account };
  }

  async listServices(): Promise<ServiceEntry[]> {
    await this.beforeRequest();
    this.requireAdministrator();
    return this.previewState === 'empty' ? [] : this.services.map((service) => ({ ...service }));
  }

  async updateService(id: string, update: Pick<ServiceEntry, 'name' | 'displayOrder' | 'audience'>): Promise<ServiceEntry> {
    await this.beforeRequest();
    this.requireAdministrator();
    const service = this.services.find((entry) => entry.id === id);
    if (!service) {
      throw new Error('The service could not be found.');
    }
    service.name = update.name;
    service.displayOrder = update.displayOrder;
    service.audience = update.audience;
    return { ...service };
  }

  private async beforeRequest(): Promise<void> {
    if (this.previewState === 'loading') {
      await new Promise<void>(() => undefined);
      return;
    }
    if (this.previewState === 'error') {
      throw new Error('ProgramX could not reach the service. Try again.');
    }
    await new Promise<void>((resolve) => window.setTimeout(resolve, 120));
  }

  private findAccount(id: string): Account {
    const account = this.accounts.find((entry) => entry.id === id);
    if (!account) {
      throw new Error('The account could not be found.');
    }
    return account;
  }

  private requireAdministrator(): void {
    if (this.identity?.role !== 'admin') {
      throw new Error('Administrator access is required.');
    }
  }
}
