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

export interface OsmStatus {
  health: 'healthy' | 'unhealthy';
  latestCachedAt: string | null;
  requestedScopes: string[] | null;
  grantedScopes: string[] | null;
}

export interface Account {
  id: string;
  username: string;
  email: string;
  role: UserRole;
  status: AccountStatus;
  hasScoutsRole: boolean;
  hasScoutingRole: boolean;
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
  updateAccountScoutingRole(id: string, enabled: boolean): Promise<Account>;
  updateAccountStatus(id: string, status: AccountStatus): Promise<Account>;
  listServices(): Promise<ServiceEntry[]>;
  updateService(id: string, update: Pick<ServiceEntry, 'name' | 'displayOrder' | 'audience'>): Promise<ServiceEntry>;
  startOsmAuthorization(): Promise<string>;
  getOsmStatus(): Promise<OsmStatus>;
  flushOsmCache(): Promise<void>;
  listUpcomingScoutsActivities(): Promise<UpcomingScoutsActivity[]>;
  listDashboardActivityExtras(onItem: (item: DashboardActivityExtra) => void, signal?: AbortSignal): Promise<void>;
  getDashboardActivityExtra(type: 'meeting' | 'event', id: string, kind: ActivityExtraKind): Promise<ActivityExtra>;
  listUpcomingActivitiesWithFiles(): Promise<UpcomingActivityWithFiles[]>;
  listUpcomingAtHome(): Promise<UpcomingActivityAtHome[]>;
  getUpcomingScoutsActivity(type: 'meeting' | 'event', id: string): Promise<UpcomingScoutsActivityDetail>;
  getMeetingSchedule(id: string): Promise<UpcomingMeetingSchedule>;
  listUpcomingScoutsFiles(type: 'meeting' | 'event', id: string): Promise<ScoutsSectionFile[]>;
  getUpcomingScoutsFile(type: 'meeting' | 'event', id: string, fileId: string): Promise<Blob>;
  listScoutsFiles(): Promise<ScoutsSectionFile[]>;
  getScoutsFile(id: string): Promise<Blob>;
  listScoutsActivities(from?: string, to?: string, offset?: number, limit?: number): Promise<ScoutsActivitiesResponse>;
  getScoutsActivity(type: 'meeting' | 'event', id: string): Promise<ScoutsActivity>;
  getScoutsAttachment(type: 'meeting' | 'event', id: string, attachmentId: string): Promise<Blob>;
  listScoutsRss(): Promise<ScoutsRssResponse>;
  listScoutScoreTerms(): Promise<ScoutScoreTerm[]>;
  listScoutScoreReasons(): Promise<ScoutScoreReason[]>;
  getScoutScoreDashboard(termId?: string): Promise<ScoutScoreDashboard>;
  listScoutScoreMembers(): Promise<ScoutScoreMember[]>;
  listScoutScores(query: ScoutScoreManagementQuery): Promise<ScoutScoreManagementPage>;
  getScoutScore(id: string): Promise<ScoutScoreManagementItem>;
  addScoutScore(request: CreateScoutScoreRequest): Promise<ScoutScoreManagementItem>;
  previewScoutScoreImport(file: File): Promise<ScoutScoreImportPreview>;
  commitScoutScoreImport(request: CommitScoutScoreImportRequest): Promise<ScoutScoreImportResult>;
  previewScoutAttendance(date: string): Promise<ScoutAttendancePreview>;
  commitScoutAttendance(date: string, revision: string): Promise<ScoutScoreImportResult>;
  deleteScoutScore(id: string): Promise<void>;
  bulkDeleteScoutScores(ids: string[]): Promise<void>;
  toggleScoutScoresDisplayed(ids: string[]): Promise<void>;
  getScoutRequestSummary(termId: string): Promise<ScoutRequestSummary>;
  listScoutRequests(query: ScoutRequestQuery): Promise<ScoutRequestPage>;
  listScoutMessages(): Promise<ScoutMessage[]>;
  listManagedScoutMessages(page: number): Promise<ScoutMessagePage>;
  addScoutMessage(request: CreateScoutMessage): Promise<ScoutMessage>;
  deleteScoutMessages(ids: string[]): Promise<void>;
}

export interface ScoutMessage {
  id: string;
  heading: string;
  body: string;
  author: string;
  postedAt: string;
  expiresAt: string | null;
}

export interface ScoutMessagePage {
  items: ScoutMessage[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CreateScoutMessage {
  heading: string;
  body: string;
  author: string;
  expirationLocal: string | null;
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
  helpersRequired?: number | null;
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

export interface UpcomingMeetingSchedule {
  preparation: string | null;
  startOfMeeting: string | null;
  games: string | null;
  activity: string | null;
  endOfMeeting: string | null;
  activities: UpcomingScoutsAtHomeActivity[] | null;
  staffing: UpcomingMeetingStaffing | null;
}

export interface UpcomingMeetingStaffing {
  leaderName: string | null;
  leaderNameAvailable: boolean;
  leaderNotes: string | null;
  adultsRequired: number | null;
  adultNotes: string | null;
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

export type ScoutRequestSortBy =
  'recordedAt' | 'page' | 'username' | 'source' | 'type' | 'parentPortal' | 'referrer' | 'statusCode' | 'durationMs' | 'browser';

export interface ScoutRequestSummary {
  startDate: string;
  endDate: string;
  days: { date: string; visits: number; parentPortalVisits: number }[];
  sources: { source: string | null; type: string | null; count: number }[];
}

export interface ScoutRequest {
  id: number;
  recordedAt: string;
  page: string;
  username: string | null;
  source: string | null;
  type: string | null;
  parentPortal: boolean;
  referrer: string | null;
  statusCode: number | null;
  durationMs: number | null;
  browser: string;
}

export interface ScoutRequestPage {
  items: ScoutRequest[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface ScoutRequestQuery {
  termId: string;
  page: number;
  sortBy: ScoutRequestSortBy;
  sortDirection: 'asc' | 'desc';
  date?: string;
  pagePath?: string;
  username?: string;
  source?: string;
  type?: string;
  parentPortal?: string;
  referrer?: string;
  statusCode?: string;
  minimumDurationMs?: string;
  browser?: string;
}

export interface ScoutScoreTerm {
  id: string;
  name: string;
  startDate: string;
  endDate: string;
  isCurrent: boolean;
}

export interface ScoutScoreReason {
  id: string;
  name: string;
  score: number;
}

export interface ScoutScoreChartPoint {
  date: string;
  total: number;
}

export interface ScoutScoreChartSeries {
  patrolId: string;
  patrolName: string;
  points: ScoutScoreChartPoint[];
  observedPoints: ScoutScoreChartPoint[] | null;
}

export interface ScoutScoreWeekItem {
  date: string;
  score: number;
  reason: string;
}

export interface ScoutScoreScoringWeek {
  startDate: string;
  endDate: string;
  previousStartDate: string;
  previousEndDate: string;
  difference: number;
  scores: ScoutScoreWeekItem[];
}

export interface ScoutScorePatrolSummary {
  patrolId: string;
  patrolName: string;
  currentTotal: number;
  weeklyDifference: number | null;
  currentWeekScores: ScoutScoreWeekItem[];
  latestScoringWeek: ScoutScoreScoringWeek | null;
}

export interface ScoutScoreActivity {
  date: string;
  patrolName: string;
  reason: string;
  score: number;
}

export interface ScoutScoreActivityWeek {
  isCurrentWeek: boolean;
  startDate: string | null;
  endDate: string | null;
  scores: ScoutScoreActivity[];
}

export interface ScoutScoreDashboard {
  termId: string;
  termName: string;
  startDate: string;
  endDate: string;
  series: ScoutScoreChartSeries[];
  patrols: ScoutScorePatrolSummary[];
  previousWeekActivity: ScoutScoreActivity[] | null;
  activityWeek: ScoutScoreActivityWeek | null;
  undisplayedWeeks: {
    count: number;
    mostRecentDisplayedWeekStart: string | null;
    mostRecentDisplayedWeekEnd: string | null;
  } | null;
  includesUndisplayed: boolean;
}

export interface ScoutScoreMember {
  memberId: string;
  name: string;
  patrolId: string;
  patrolName: string;
}

export interface ScoutScoreManagementItem {
  id: string;
  enteredAt: string;
  scoreDate: string;
  score: number;
  reasonId: string;
  reason: string;
  displayed: boolean;
  enteredBy: string;
  termId: string | null;
  termName: string | null;
}

export type ScoutScoreSortBy = 'enteredAt' | 'scoreDate' | 'score' | 'reason' | 'displayed' | 'enteredBy' | 'term';

export interface ScoutScoreManagementQuery {
  page: number;
  pageSize: number;
  sortBy: ScoutScoreSortBy;
  sortDirection: 'asc' | 'desc';
  termId?: string;
  score?: number;
  reasonId?: string;
  enteredBy?: string;
}

export interface ScoutScoreManagementPage {
  items: ScoutScoreManagementItem[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CreateScoutScoreRequest {
  memberId: string;
  scoreDate: string;
  reasonId: string;
  details: string | null;
  displayed: boolean;
}

export interface ScoutScoreImportPreviewRow {
  rowNumber: number;
  member: string;
  scoreDate: string | null;
  reason: string;
  details: string | null;
  memberId: string | null;
  patrolId: string | null;
  patrolName: string | null;
  reasonId: string | null;
  score: number | null;
  candidateReasons: ScoutScoreReason[];
  errors: string[];
  memberNotFound: boolean;
}

export interface ScoutScoreImportPreview {
  rows: ScoutScoreImportPreviewRow[];
}

export interface CommitScoutScoreImportItem {
  memberId: string;
  scoreDate: string;
  reasonId: string;
  details: string | null;
}

export interface CommitScoutScoreImportRequest {
  items: CommitScoutScoreImportItem[];
}

export interface ScoutScoreImportResult {
  createdCount: number;
  skippedCount: number;
}

export interface ScoutAttendancePreview {
  date: string;
  revision: string;
  rows: { memberId: string; name: string; patrolName: string; present: boolean | null; mark: 'Yes' | 'No' | 'Absent' | null; alreadyScored: boolean }[];
}
