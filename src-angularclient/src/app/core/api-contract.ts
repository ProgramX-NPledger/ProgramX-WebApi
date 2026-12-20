export type UserRole = 'normal' | 'admin';
export type AccountStatus = 'Active' | 'Suspended';
export type ServiceStatus = 'Available' | 'Restricted';
export type ServiceAudience = 'All users' | 'Normal users' | 'Administrators';

export interface UserIdentity {
  username: string;
  email: string;
  role: UserRole;
}

export interface HomeService {
  id: string;
  name: string;
  friendlyName: string;
  status: ServiceStatus;
}

export interface HomeResponse {
  user: UserIdentity | null;
  context: string;
  services: HomeService[];
}

export interface HealthResponse {
  status: string;
  services: Record<string, string>;
}

export interface Account {
  id: string;
  username: string;
  email: string;
  role: UserRole;
  status: AccountStatus;
}

export interface ServiceEntry {
  id: string;
  name: string;
  displayOrder: number;
  audience: ServiceAudience;
  status: ServiceStatus;
}

export interface SignInRequest {
  username: string;
  password: string;
}

export interface CreateAccountRequest {
  username: string;
  email: string;
  password: string;
}

export type ScoutsActivityType = 'meeting' | 'event';

export interface ScoutsAttachment {
  id: string;
  name: string;
  contentType: string;
  sizeBytes: number;
}

export interface ScoutsActivity {
  id: string;
  type: ScoutsActivityType;
  title: string;
  description: string | null;
  startsAt: string;
  endsAt: string | null;
  backgroundColor: string | null;
  locationAvailable: boolean | null;
  kitListName: string | null;
  confirmationDeadline: string | null;
  needsHelpers: boolean | null;
  atHomeEnabled: boolean | null;
  attachments: ScoutsAttachment[];
  parentPortalUrl: string;
}

export interface ScoutsActivityPage {
  items: ScoutsActivity[];
  offset: number;
  limit: number;
  hasMore: boolean;
}

export interface ScoutsFeedItem {
  title: string;
  url: string;
  publishedAt: string | null;
  summary: string | null;
  source: string;
  pillColour: string;
}

export interface ScoutsFeeds {
  items: ScoutsFeedItem[];
  unavailableSources: string[];
}

export interface ScoutsActivityQuery {
  offset?: number;
  limit?: number;
}

/** Raised for failed API calls; `retryAfterSeconds` is set for rate-limited (429) responses when the server supplied it. */
export class ApiRequestError extends Error {
  constructor(message: string, readonly status: number, readonly retryAfterSeconds: number | null = null) {
    super(message);
    this.name = 'ApiRequestError';
  }
}

export interface ApiClient {
  getHealth(): Promise<HealthResponse>;
  getCurrentUser(): Promise<UserIdentity | null>;
  signIn(request: SignInRequest): Promise<UserIdentity>;
  signOut(): Promise<void>;
  getHome(): Promise<HomeResponse>;
  listAccounts(): Promise<Account[]>;
  provisionAccount(request: CreateAccountRequest): Promise<Account>;
  updateAccountRole(id: string, role: UserRole): Promise<Account>;
  updateAccountStatus(id: string, status: AccountStatus): Promise<Account>;
  listServices(): Promise<ServiceEntry[]>;
  updateService(id: string, update: Pick<ServiceEntry, 'name' | 'displayOrder' | 'audience'>): Promise<ServiceEntry>;
  getScoutsActivities(query?: ScoutsActivityQuery): Promise<ScoutsActivityPage>;
  getScoutsActivity(type: ScoutsActivityType, id: string): Promise<ScoutsActivity>;
  getScoutsFeeds(): Promise<ScoutsFeeds>;
  scoutsAttachmentUrl(type: ScoutsActivityType, id: string, attachmentId: string): string;
}
