export type UserRole = 'normal' | 'admin';
export type AccountStatus = 'Active' | 'Suspended';
export type ServiceStatus = 'Available' | 'Restricted';
export type ServiceAudience = 'All users' | 'Normal users' | 'Administrators';

export interface UserIdentity {
  username: string;
  email: string;
  role: UserRole;
  hasScoutsRole: boolean;
  roles?: string[];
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
  hasScoutsRole: boolean;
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

export interface ApiClient {
  getHealth(): Promise<HealthResponse>;
  getCurrentUser(): Promise<UserIdentity | null>;
  signIn(request: SignInRequest): Promise<UserIdentity>;
  signOut(): Promise<void>;
  getHome(): Promise<HomeResponse | null>;
  listAccounts(): Promise<Account[]>;
  provisionAccount(request: CreateAccountRequest): Promise<Account>;
  updateAccountRole(id: string, role: UserRole): Promise<Account>;
  updateAccountScoutsRole(id: string, enabled: boolean): Promise<Account>;
  updateAccountStatus(id: string, status: AccountStatus): Promise<Account>;
  listServices(): Promise<ServiceEntry[]>;
  updateService(id: string, update: Pick<ServiceEntry, 'name' | 'displayOrder' | 'audience'>): Promise<ServiceEntry>;
  startOsmAuthorization(): Promise<string>;
  flushOsmCache(): Promise<void>;
  listUpcomingScoutsActivities(): Promise<UpcomingScoutsActivity[]>;
  listDashboardActivityExtras(onItem: (item: DashboardActivityExtra) => void, signal?: AbortSignal): Promise<void>;
  getDashboardActivityExtra(type: 'meeting' | 'event', id: string, kind: ActivityExtraKind): Promise<ActivityExtra>;
  listUpcomingActivitiesWithFiles(): Promise<UpcomingActivityWithFiles[]>;
  listUpcomingAtHome(): Promise<UpcomingActivityAtHome[]>;
  getUpcomingScoutsActivity(type: 'meeting' | 'event', id: string): Promise<UpcomingScoutsActivityDetail>;
  listUpcomingScoutsFiles(type: 'meeting' | 'event', id: string): Promise<ScoutsSectionFile[]>;
  getUpcomingScoutsFile(type: 'meeting' | 'event', id: string, fileId: string): Promise<Blob>;
  listScoutsFiles(): Promise<ScoutsSectionFile[]>;
  getScoutsFile(id: string): Promise<Blob>;
  listScoutsActivities(from?: string, to?: string, offset?: number, limit?: number): Promise<ScoutsActivitiesResponse>;
  getScoutsActivity(type: 'meeting' | 'event', id: string): Promise<ScoutsActivity>;
  getScoutsAttachment(type: 'meeting' | 'event', id: string, attachmentId: string): Promise<Blob>;
  listScoutsRss(): Promise<ScoutsRssResponse>;
}

export interface ScoutsSectionFile {
  id: string;
  name: string;
  sizeBytes: number;
}

export interface UpcomingActivityWithFiles {
  type: 'meeting' | 'event';
  id: string;
}

export interface UpcomingActivityAtHome extends UpcomingActivityWithFiles {
  enabled: boolean | null;
}

export type ActivityExtraKind = 'description' | 'at-home' | 'badges' | 'files';

export interface ActivityExtra {
  description: string | null;
  enabled: boolean | null;
  badges: UpcomingScoutsBadge[] | null;
  hasFiles: boolean | null;
  startTime: string | null;
  endTime: string | null;
}

export interface DashboardActivityExtra {
  type: 'meeting' | 'event';
  id: string;
  kind: ActivityExtraKind;
  extra: ActivityExtra | null;
  correlationId: string | null;
}

export interface UpcomingScoutsActivity {
  id: string;
  type: 'meeting' | 'event';
  title: string;
  date: string;
  startTime: string | null;
  endTime: string | null;
  needsHelpers: boolean | null;
  badges: UpcomingScoutsBadge[] | null;
  durationDays: number | null;
  atHomeEnabled?: boolean | null;
  description?: string | null;
  descriptionUnavailable?: boolean;
}

export interface UpcomingScoutsActivityDetail {
  activity: UpcomingScoutsActivity;
  description: string | null;
  kitList: UpcomingScoutsKitList | null;
  kitListUnavailable?: boolean;
  maximumAttendees: number | null;
  attendanceLimitUnavailable: boolean;
  bookingSettings: UpcomingScoutsBookingSettings | null;
  atHome?: UpcomingScoutsAtHome | null;
  atHomeUnavailable?: boolean;
}

export interface UpcomingScoutsAtHome {
  introduction: string | null;
  activities: UpcomingScoutsAtHomeActivity[];
}

export interface UpcomingScoutsAtHomeActivity {
  id: string;
  title: string;
  description: string | null;
  resources: string | null;
  instructions: string | null;
}

export interface UpcomingScoutsBookingSettings {
  confirmationDeadline: string | null;
  confirmationDeadlineAvailable: boolean;
  allowChanges: boolean | null;
}

export interface UpcomingScoutsKitItem {
  heading: string;
  name: string;
  description: string | null;
  quantity: number;
}

export interface UpcomingScoutsKitList {
  name: string;
  instructions: string | null;
  items: UpcomingScoutsKitItem[];
}

export interface UpcomingScoutsBadge {
  name: string;
  imageUrl: string;
}

export interface ScoutsAttachment {
  id: string;
  name: string;
  type: string;
  sizeBytes: number;
}

export interface ScoutsActivity {
  id: string;
  type: 'meeting' | 'event';
  title: string;
  start: string;
  status: string;
  location: string;
  description: string | null;
  attachments: ScoutsAttachment[];
}

export interface ScoutsActivitiesResponse {
  items: ScoutsActivity[];
  offset: number;
  limit: number;
  hasMore: boolean;
}

export interface ScoutsRssPost {
  source: string;
  title: string;
  published: string;
  url: string;
  dateKind: 'published' | 'event';
}

export interface ScoutsRssResponse {
  items: ScoutsRssPost[];
  unavailableSources: string[];
}
