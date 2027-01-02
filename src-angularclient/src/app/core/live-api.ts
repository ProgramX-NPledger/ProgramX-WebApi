import type {
  Account,
  AccountStatus,
  ActivityExtra,
  ActivityExtraKind,
  ApiClient,
  CreateAccountRequest,
  DashboardActivityExtra,
  HealthResponse,
  HomeResponse,
  OsmStatus,
  ServiceAudience,
  ServiceEntry,
  SignInRequest,
  ScoutsActivitiesResponse,
  ScoutsActivity,
  ScoutsAttachment,
  ScoutsRssResponse,
  ScoutsSectionFile,
  CommitScoutScoreImportRequest,
  CreateScoutMessage,
  CreateScoutScoreRequest,
  ScoutMessage,
  ScoutMessagePage,
  ScoutScoreChartSeries,
  ScoutScoreDashboard,
  ScoutScoreImportPreview,
  ScoutAttendancePreview,
  ScoutScoreManagementItem,
  ScoutScoreManagementPage,
  ScoutScoreMember,
  ScoutScoreReason,
  ScoutScoreTerm,
  ScoutScoreManagementQuery,
  ScoutRequestPage,
  ScoutRequestQuery,
  ScoutRequestSummary,
  UserIdentity,
  UserRole,
  UpcomingScoutsActivity,
  UpcomingScoutsBadge,
  UpcomingScoutsActivityDetail,
  UpcomingMeetingSchedule
} from './api-contract';
import { communicationStatus } from './communication-status';

// config.js (overwritten at deploy time) sets the absolute API origin; defaults to the dev proxy.
const configuredApiOrigin = (globalThis as { programxApiOrigin?: string }).programxApiOrigin ?? '';
export const apiBaseUrl = `${configuredApiOrigin.replace(/\/+$/, '')}/api`;
const accessTokenStorageKey = 'programx.accessToken';

export function getAccessToken(): string | null {
  return window.localStorage.getItem(accessTokenStorageKey);
}

function parseDashboardActivityExtra(input: unknown, kind: ActivityExtraKind): ActivityExtra {
  const value = asRecord(input, 'activity information');
  const description = value['description'] == null ? null : asString(value['description'], 'activity description');
  const enabled = value['enabled'] == null ? null : asBoolean(value['enabled'], 'at-home status');
  const hasFiles = value['hasFiles'] == null ? null : asBoolean(value['hasFiles'], 'files status');
  const badges = value['badges'] == null ? null : parseActivityBadges(value['badges']);
  const readTime = (time: unknown): string | null => {
    if (time == null) return null;
    if (typeof time !== 'string' || !/^([01]\d|2[0-3]):[0-5]\d$/.test(time)) throw new Error('Invalid activity time.');
    return time;
  };
  if ((kind === 'at-home' && enabled === null) || (kind === 'files' && hasFiles === null) ||
      (kind === 'badges' && badges === null)) throw new Error('Incomplete activity information.');
  return { description, enabled, hasFiles, badges, startTime: readTime(value['startTime']), endTime: readTime(value['endTime']) };
}

interface AccountDto {
  id: string;
  username: string;
  email: string;
  role: UserRole;
  status: AccountStatus;
  hasScoutsRole: boolean;
  hasScoutingRole: boolean;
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
  hasScoutsRole: boolean;
  roles?: string[];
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

function asBoolean(value: unknown, label: string): boolean {
  if (typeof value !== 'boolean') {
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

function asDateString(value: unknown, label: string): string {
  const result = asString(value, label);
  if (!Number.isFinite(Date.parse(result))) throw new Error(`Invalid ${label} response.`);
  return result;
}

function asNullableString(value: unknown, label: string): string | null {
  return value == null ? null : asString(value, label);
}

function parseScoutScoreReason(input: unknown): ScoutScoreReason {
  const reason = asRecord(input, 'Scout score reason');
  const score = asNumber(reason['score'], 'score reason value');
  if (score !== -1 && score !== 1) throw new Error('Invalid Scout score reason.');
  return {
    id: asString(reason['id'], 'score reason id'),
    name: asString(reason['name'], 'score reason name'),
    score
  };
}

function parseScoutScoreTerm(input: unknown): ScoutScoreTerm {
  const term = asRecord(input, 'Scout score term');
  return {
    id: asString(term['id'], 'score term id'),
    name: asString(term['name'], 'score term name'),
    startDate: asDateString(term['startDate'], 'score term start date'),
    endDate: asDateString(term['endDate'], 'score term end date'),
    isCurrent: asBoolean(term['isCurrent'], 'current score term')
  };
}

function parseScoutScoreManagementItem(input: unknown): ScoutScoreManagementItem {
  const item = asRecord(input, 'Scout score');
  const score = asNumber(item['score'], 'score value');
  if (score !== -1 && score !== 1) throw new Error('Invalid Scout score.');
  return {
    id: asString(item['id'], 'score id'),
    enteredAt: asDateString(item['enteredAt'], 'score entry date'),
    scoreDate: asDateString(item['scoreDate'], 'score date'),
    score,
    reasonId: asString(item['reasonId'], 'score reason id'),
    reason: asString(item['reason'], 'score reason'),
    displayed: asBoolean(item['displayed'], 'score visibility'),
    enteredBy: asString(item['enteredBy'], 'score entry identity'),
    termId: asNullableString(item['termId'], 'score term id'),
    termName: asNullableString(item['termName'], 'score term name')
  };
}

function parseScoutMessage(input: unknown): ScoutMessage {
  const message = asRecord(input, 'Scout message');
  return {
    id: asString(message['id'], 'message id'),
    heading: asString(message['heading'], 'message heading'),
    body: asString(message['body'], 'message body'),
    author: asString(message['author'], 'message author'),
    postedAt: asDateString(message['postedAt'], 'message posting date'),
    expiresAt: message['expiresAt'] === null ? null : asDateString(message['expiresAt'], 'message expiration')
  };
}

function parseScoutScoreDashboard(input: unknown): ScoutScoreDashboard {
  const dashboard = asRecord(input, 'Scout score dashboard');
  const parseChartPoint = (inputPoint: unknown) => {
    const point = asRecord(inputPoint, 'score chart point');
    return {
      date: asDateString(point['date'], 'score chart date'),
      total: asNumber(point['total'], 'score chart total')
    };
  };
  const parseWeekItem = (inputScore: unknown) => {
    const score = asRecord(inputScore, 'week score');
    return {
      date: asDateString(score['date'], 'week score date'),
      score: asNumber(score['score'], 'week score'),
      reason: asString(score['reason'], 'week score reason')
    };
  };
  const series: ScoutScoreChartSeries[] = asArray(dashboard['series'], 'score chart series').map((inputSeries) => {
    const item = asRecord(inputSeries, 'score chart series');
    return {
      patrolId: asString(item['patrolId'], 'Patrol id'),
      patrolName: asString(item['patrolName'], 'Patrol name'),
      points: asArray(item['points'], 'score chart points').map(parseChartPoint),
      observedPoints: item['observedPoints'] === undefined ? null
        : asArray(item['observedPoints'], 'observed score chart points').map(parseChartPoint)
    };
  });
  const patrols = asArray(dashboard['patrols'], 'score Patrol summaries').map((inputPatrol) => {
    const patrol = asRecord(inputPatrol, 'score Patrol summary');
    const weeklyDifference = patrol['weeklyDifference'];
    const week = patrol['latestScoringWeek'] === undefined ? null
      : asRecord(patrol['latestScoringWeek'], 'latest scoring week');
    return {
      patrolId: asString(patrol['patrolId'], 'Patrol id'),
      patrolName: asString(patrol['patrolName'], 'Patrol name'),
      currentTotal: asNumber(patrol['currentTotal'], 'Patrol total'),
      weeklyDifference: weeklyDifference == null ? null : asNumber(weeklyDifference, 'weekly difference'),
      currentWeekScores: asArray(patrol['currentWeekScores'], 'current week scores').map(parseWeekItem),
      latestScoringWeek: week === null ? null : {
        startDate: asDateString(week['startDate'], 'latest scoring week start'),
        endDate: asDateString(week['endDate'], 'latest scoring week end'),
        previousStartDate: asDateString(week['previousStartDate'], 'previous scoring week start'),
        previousEndDate: asDateString(week['previousEndDate'], 'previous scoring week end'),
        difference: asNumber(week['difference'], 'scoring week difference'),
        scores: asArray(week['scores'], 'latest scoring week scores').map(parseWeekItem)
      }
    };
  });
  const parseActivity = (inputActivity: unknown) => {
    const activity = asRecord(inputActivity, 'week activity');
    return {
      date: asDateString(activity['date'], 'activity date'),
      patrolName: asString(activity['patrolName'], 'activity Patrol name'),
      reason: asString(activity['reason'], 'activity reason'),
      score: asNumber(activity['score'], 'activity score')
    };
  };
  const activityWeek = dashboard['activityWeek'] === undefined ? null
    : asRecord(dashboard['activityWeek'], 'activity week');
  const undisplayedWeeks = dashboard['undisplayedWeeks'] === undefined ? null
    : asRecord(dashboard['undisplayedWeeks'], 'undisplayed weeks');
  const undisplayedCount = undisplayedWeeks === null ? null : asNumber(undisplayedWeeks['count'], 'undisplayed week count');
  if (undisplayedCount !== null && (!Number.isInteger(undisplayedCount) || undisplayedCount < 0)) {
    throw new Error('Invalid undisplayed week count response.');
  }
  return {
    termId: asString(dashboard['termId'], 'score term id'),
    termName: asString(dashboard['termName'], 'score term name'),
    startDate: asDateString(dashboard['startDate'], 'score term start date'),
    endDate: asDateString(dashboard['endDate'], 'score term end date'),
    series,
    patrols,
    previousWeekActivity: dashboard['previousWeekActivity'] === undefined ? null
      : asArray(dashboard['previousWeekActivity'], 'previous week activity').map(parseActivity),
    activityWeek: activityWeek === null ? null : {
      isCurrentWeek: asBoolean(activityWeek['isCurrentWeek'], 'activity week type'),
      startDate: activityWeek['startDate'] === null ? null : asDateString(activityWeek['startDate'], 'activity week start'),
      endDate: activityWeek['endDate'] === null ? null : asDateString(activityWeek['endDate'], 'activity week end'),
      scores: asArray(activityWeek['scores'], 'activity week scores').map(parseActivity)
    },
    undisplayedWeeks: undisplayedWeeks === null || undisplayedCount === null ? null : {
      count: undisplayedCount,
      mostRecentDisplayedWeekStart: undisplayedWeeks['mostRecentDisplayedWeekStart'] === null ? null
        : asDateString(undisplayedWeeks['mostRecentDisplayedWeekStart'], 'latest displayed week start'),
      mostRecentDisplayedWeekEnd: undisplayedWeeks['mostRecentDisplayedWeekEnd'] === null ? null
        : asDateString(undisplayedWeeks['mostRecentDisplayedWeekEnd'], 'latest displayed week end')
    },
    includesUndisplayed: dashboard['includesUndisplayed'] === undefined ? false
      : asBoolean(dashboard['includesUndisplayed'], 'undisplayed score inclusion')
  };
}

function parseScoutScoreImportPreview(input: unknown): ScoutScoreImportPreview {
  const preview = asRecord(input, 'score import preview');
  return {
    rows: asArray(preview['rows'], 'score import rows').map((inputRow) => {
      const row = asRecord(inputRow, 'score import row');
      const score = row['score'];
      return {
        rowNumber: asNumber(row['rowNumber'], 'CSV row number'),
        member: asString(row['member'], 'CSV Member'),
        scoreDate: row['scoreDate'] == null ? null : asDateString(row['scoreDate'], 'CSV score date'),
        reason: asString(row['reason'], 'CSV reason'),
        details: asNullableString(row['details'], 'CSV notes'),
        memberId: asNullableString(row['memberId'], 'resolved Member id'),
        patrolId: asNullableString(row['patrolId'], 'resolved Patrol id'),
        patrolName: asNullableString(row['patrolName'], 'resolved Patrol name'),
        reasonId: asNullableString(row['reasonId'], 'resolved reason id'),
        score: score == null ? null : asNumber(score, 'resolved score'),
        candidateReasons: asArray(row['candidateReasons'], 'candidate score reasons').map(parseScoutScoreReason),
        errors: asArray(row['errors'], 'CSV row errors').map((error) => asString(error, 'CSV row error')),
        memberNotFound: asBoolean(row['memberNotFound'], 'CSV Member not found')
      };
    })
  };
}

function parseScoutsFile(item: unknown): ScoutsSectionFile {
  const file = asRecord(item, 'Scouts file');
  const id = asString(file['id'], 'file id');
  const name = asString(file['name'], 'file name');
  const sizeBytes = asNumber(file['sizeBytes'], 'file size');
  if (!/^[1-9]\d*$/.test(id) || !name.trim() || !Number.isSafeInteger(sizeBytes) || sizeBytes < 0) {
    throw new Error('Invalid Scouts file.');
  }
  return { id, name, sizeBytes };
}

async function downloadScoutsFile(path: string): Promise<Blob> {
  const stop = communicationStatus.start();
  try {
    const response = await fetch(`${apiBaseUrl}${path}`, { headers: { Accept: 'application/octet-stream' } });
    if (!response.ok) {
      await response.body?.cancel();
      throw new ApiRequestError(`File download failed (${response.status}).`, response.status, response.headers.get('Retry-After') ?? undefined);
    }
    return await response.blob();
  } finally {
    stop();
  }
}

function parseActivityBadges(value: unknown): UpcomingScoutsBadge[] {
  return asArray(value, 'activity badges').map((item) => {
    const badge = asRecord(item, 'activity badge');
    const name = asString(badge['name'], 'badge name');
    const imageUrl = new URL(asString(badge['imageUrl'], 'badge image URL'));
    if (!name.trim() || imageUrl.protocol !== 'https:' || imageUrl.hostname !== 'oymcdn.co.uk' ||
        imageUrl.port || imageUrl.username || imageUrl.password || imageUrl.search || imageUrl.hash ||
        !/^\/sites\/onlinescoutmanager\.co\.uk\/badge_images\/[A-Za-z0-9._-]+\.(png|jpe?g|webp)$/i.test(imageUrl.pathname) ||
        imageUrl.pathname.includes('..')) {
      throw new Error('Invalid Scouts badge.');
    }
    return { name, imageUrl: imageUrl.toString() };
  });
}

function parseProgrammeActivities(value: unknown, label: 'at-home' | 'programme'): NonNullable<UpcomingScoutsActivityDetail['atHome']>['activities'] {
  const seen = new Set<string>();
  return asArray(value, `${label} activities`).map(entry => {
    const item = asRecord(entry, `${label} activity`);
    const id = asString(item['id'], `${label} activity id`);
    const title = asString(item['title'], `${label} activity title`);
    const description = item['description'];
    const resources = item['resources'];
    const instructions = item['instructions'];
    if (!/^[0-9]{1,20}$/.test(id) || !title.trim() || seen.has(id) ||
        (description !== null && typeof description !== 'string') ||
        (resources !== null && typeof resources !== 'string') ||
        (instructions !== null && typeof instructions !== 'string')) {
      throw new Error(`Invalid ${label} activity.`);
    }
    seen.add(id);
    return { id, title, description, resources, instructions };
  });
}

function parseUpcomingActivity(item: unknown): UpcomingScoutsActivity {
  const value = asRecord(item, 'upcoming Scouts activity');
  const type = asString(value['type'], 'activity type');
  if (type !== 'meeting' && type !== 'event') throw new Error('Invalid Scouts activity type.');
  const date = asString(value['date'], 'activity date');
  if (!/^\d{4}-\d{2}-\d{2}$/.test(date) || Number.isNaN(Date.parse(`${date}T00:00:00Z`))) {
    throw new Error('Invalid Scouts activity date.');
  }
  const readTime = (time: unknown): string | null => {
    // The previous API version omits these fields during deployment.
    if (time === null || time === undefined) return null;
    if (typeof time !== 'string' || !/^([01]\d|2[0-3]):[0-5]\d$/.test(time)) {
      throw new Error('Invalid Scouts activity time.');
    }
    return time;
  };
  const needsHelpers = value['needsHelpers'] ?? null;
  if (needsHelpers !== null && typeof needsHelpers !== 'boolean') {
    throw new Error('Invalid Scouts activity helper status.');
  }
  const helpersRequired = value['helpersRequired'] ?? null;
  if (helpersRequired !== null && (typeof helpersRequired !== 'number' ||
      !Number.isSafeInteger(helpersRequired) || helpersRequired < 0)) {
    throw new Error('Invalid Scouts activity helper count.');
  }
  const atHomeEnabled = value['atHomeEnabled'] ?? null;
  if (atHomeEnabled !== null && typeof atHomeEnabled !== 'boolean') {
    throw new Error('Invalid Scouts at-home status.');
  }
  const description = value['description'] == null ? null : asString(value['description'], 'activity description');
  const descriptionUnavailable = value['descriptionUnavailable'] ?? false;
  if (typeof descriptionUnavailable !== 'boolean') throw new Error('Invalid Scouts activity description status.');
  const durationDays = value['durationDays'] ?? null;
  if (durationDays !== null && (typeof durationDays !== 'number' || !Number.isSafeInteger(durationDays) || durationDays < 1)) {
    throw new Error('Invalid Scouts activity duration.');
  }
  const badges = value['badges'] == null ? null : parseActivityBadges(value['badges']);
  return {
    id: asString(value['id'], 'activity id'), type, title: asString(value['title'], 'activity title'), date,
    startTime: readTime(value['startTime']), endTime: readTime(value['endTime']), needsHelpers, helpersRequired, badges, durationDays,
    atHomeEnabled, description, descriptionUnavailable
  };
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
    status,
    hasScoutsRole: asBoolean(account['hasScoutsRole'], 'account Scouts role'),
    hasScoutingRole: asBoolean(account['hasScoutingRole'], 'account Scouting role')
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
    services: asArray(home['services'], 'home services').map(parseService),
    hasScoutsRole: asBoolean(home['hasScoutsRole'], 'home Scouts role'),
    roles: Array.isArray(home['roles'])
      ? home['roles'].map((role) => asString(role, 'role'))
      : undefined
  };
}

function parseSignIn(value: unknown): SignInDto {
  const result = asRecord(value, 'sign-in');
  return {
    accessToken: asString(result['accessToken'], 'access token'),
    username: asString(result['username'], 'username'),
    email: asString(result['email'], 'email'),
    role: asRole(result['role']),
    hasScoutsRole: asBoolean(result['hasScoutsRole'], 'sign-in Scouts role'),
    roles: Array.isArray(result['roles'])
      ? result['roles'].map((role) => asString(role, 'role'))
      : undefined
  };
}

export class ApiRequestError extends Error {
  constructor(message: string, readonly status: number, readonly retryAfter?: string, readonly correlationId?: string) {
    super(message);
    this.name = 'ApiRequestError';
  }
}

export class LiveApiClient implements ApiClient {
  async getHealth(): Promise<HealthResponse> {
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 10_000);
    const stop = communicationStatus.start();
    try {
      const response = await fetch(`${apiBaseUrl}/health`, {
        headers: { Accept: 'application/json' }, signal: controller.signal
      });
      if (!response.ok && response.status !== 503) {
        await response.body?.cancel();
        throw new ApiRequestError(`Health check failed (${response.status}).`, response.status,
          response.headers.get('Retry-After') ?? undefined);
      }
      const health = asRecord(await response.json(), 'health');
      const status = asString(health['status'], 'health status');
      if ((response.ok && status !== 'healthy') || (response.status === 503 && status !== 'unhealthy')) {
        throw new Error('Invalid health status.');
      }
      const rawServices = asRecord(health['services'], 'health services');
      const services: Record<string, string> = {};
      for (const [service, value] of Object.entries(rawServices)) {
        const serviceStatus = asString(value, `health service ${service}`);
        if (serviceStatus !== 'healthy' && serviceStatus !== 'unhealthy') {
          throw new Error('Invalid health service status.');
        }
        services[service] = serviceStatus;
      }
      if (!Object.hasOwn(services, 'database') ||
          (status === 'healthy') !== Object.values(services).every(value => value === 'healthy')) {
        throw new Error('Invalid health services.');
      }
      return { status, services };
    } finally {
      clearTimeout(timeout);
      stop();
    }
  }

  async getCurrentUser(): Promise<UserIdentity | null> {
    if (!this.getAccessToken()) {
      return null;
    }

    try {
      const home = parseHome(await this.request('/home'));
      return { username: home.username, email: home.email, role: home.role, hasScoutsRole: home.hasScoutsRole, roles: home.roles };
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
    return { username: result.username, email: result.email, role: result.role, hasScoutsRole: result.hasScoutsRole, roles: result.roles };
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

  async getHome(): Promise<HomeResponse | null> {
    if (!this.getAccessToken()) {
      return null;
    }
    const home = parseHome(await this.request('/home'));
    return {
      user: { username: home.username, email: home.email, role: home.role, hasScoutsRole: home.hasScoutsRole, roles: home.roles },
      context: 'Program.X platform',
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

  async updateAccountScoutsRole(id: string, enabled: boolean): Promise<Account> {
    const result = asRecord(await this.request(`/admin/accounts/${encodeURIComponent(id)}/scouts-role`, {
      method: 'PATCH',
      body: JSON.stringify({ enabled })
    }), 'update account Scouts role');
    return this.toAccount(parseAccount(result['account']));
  }

  async updateAccountScoutingRole(id: string, enabled: boolean): Promise<Account> {
    const result = asRecord(await this.request(`/admin/accounts/${encodeURIComponent(id)}/scouting-role`, {
      method: 'PATCH',
      body: JSON.stringify({ enabled })
    }), 'update account Scouting role');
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

  async startOsmAuthorization(): Promise<string> {
    const result = asRecord(await this.request('/admin/osm/authorize', { method: 'POST' }), 'OSM authorization');
    const url = new URL(asString(result['url'], 'OSM authorization URL'), window.location.origin);
    const apiOrigin = new URL(apiBaseUrl, window.location.origin).origin;
    if (!configuredApiOrigin && ['localhost', '127.0.0.1', '[::1]'].includes(window.location.hostname) &&
        url.hostname === window.location.hostname && url.protocol === window.location.protocol) {
      url.host = window.location.host;
    }
    if (url.origin !== apiOrigin || url.username || url.password || url.pathname !== '/api/admin/osm/launch') {
      throw new Error('Invalid OSM authorization URL.');
    }
    return url.toString();
  }

  async flushOsmCache(): Promise<void> {
    await this.request('/admin/osm/cache', { method: 'DELETE' });
  }

  async getOsmStatus(): Promise<OsmStatus> {
    const result = asRecord(await this.request('/admin/osm/cache/status'), 'OSM status');
    const health = result['health'];
    const latestCachedAt = result['latestCachedAt'];
    const parseScopes = (value: unknown): string[] | null => {
      if (value === null) return null;
      if (!Array.isArray(value) || value.length === 0 ||
          value.some(scope => typeof scope !== 'string' || !/^[\x21\x23-\x5b\x5d-\x7e]+$/.test(scope))) {
        throw new Error('Invalid OSM status.');
      }
      return value;
    };
    if ((health !== 'healthy' && health !== 'unhealthy') ||
        (latestCachedAt !== null && (typeof latestCachedAt !== 'string' || !Number.isFinite(Date.parse(latestCachedAt))))) {
      throw new Error('Invalid OSM status.');
    }
    return { health, latestCachedAt, requestedScopes: parseScopes(result['requestedScopes']), grantedScopes: parseScopes(result['grantedScopes']) };
  }

  async listUpcomingScoutsActivities(): Promise<UpcomingScoutsActivity[]> {
    const correlationId = crypto.randomUUID();
    try {
      return asArray(await this.request('/scouts/dashboard', { headers: { 'X-Correlation-ID': correlationId } }),
        'upcoming Scouts activities').map(parseUpcomingActivity);
    } catch (error) {
      if (error instanceof ApiRequestError)
        throw new ApiRequestError(error.message, error.status, error.retryAfter, error.correlationId ?? correlationId);
      console.error('Activity listing request failed.', { correlationId });
      throw new ApiRequestError(error instanceof Error ? error.message : 'Upcoming activities are unavailable.',
        0, undefined, correlationId);
    }
  }

  async listDashboardActivityExtras(onItem: (item: DashboardActivityExtra) => void, signal?: AbortSignal): Promise<void> {
    const correlationId = crypto.randomUUID();
    const stop = communicationStatus.start();
    try {
      const response = await this.requestResponse('/scouts/dashboard/extras',
        { headers: { 'X-Correlation-ID': correlationId, Accept: 'application/x-ndjson' }, signal });
      if (!response.body) throw new Error('Missing activity information stream.');
      const reader = response.body.getReader();
      const decoder = new TextDecoder();
      let buffer = '';
      const processLine = (line: string): void => {
        const value = asRecord(JSON.parse(line), 'activity information');
        const type = value['type'];
        const id = value['id'];
        const kind = value['kind'];
        const reference = value['correlationId'];
        if ((type !== 'meeting' && type !== 'event') || typeof id !== 'string' || !/^\d{1,20}$/.test(id) ||
            (kind !== 'description' && kind !== 'at-home' && kind !== 'files' && kind !== 'badges') ||
            (kind === 'badges' && type !== 'event') || (reference != null && typeof reference !== 'string'))
          throw new Error('Invalid activity information.');
        onItem({
          type, id, kind,
          extra: value['extra'] == null ? null : parseDashboardActivityExtra(value['extra'], kind),
          correlationId: reference ?? null
        });
      };
      try {
        while (true) {
          const { value, done } = await reader.read();
          buffer += decoder.decode(value, { stream: !done });
          let newline: number;
          while ((newline = buffer.indexOf('\n')) !== -1) {
            const line = buffer.slice(0, newline);
            buffer = buffer.slice(newline + 1);
            if (line.trim()) processLine(line);
          }
          if (done) break;
        }
        if (buffer.trim()) throw new Error('Incomplete activity information stream.');
      } finally {
        await reader.cancel();
      }
    } catch (error) {
      if (error instanceof ApiRequestError)
        throw new ApiRequestError(error.message, error.status, error.retryAfter, error.correlationId ?? correlationId);
      if (signal?.aborted) throw error;
      console.error('Activity information batch request failed.', { correlationId });
      throw new ApiRequestError('Activity information is unavailable.', 0, undefined, correlationId);
    } finally {
      stop();
    }
  }

  async getDashboardActivityExtra(type: 'meeting' | 'event', id: string, kind: ActivityExtraKind): Promise<ActivityExtra> {
    const correlationId = crypto.randomUUID();
    try {
      return parseDashboardActivityExtra(await this.request(`/scouts/dashboard/${type}/${encodeURIComponent(id)}/${kind}`,
        { headers: { 'X-Correlation-ID': correlationId } }), kind);
    } catch (error) {
      if (error instanceof ApiRequestError)
        throw new ApiRequestError(error.message, error.status, error.retryAfter, error.correlationId ?? correlationId);
      console.error('Activity information request failed.', { correlationId, kind });
      throw new ApiRequestError('Activity information is unavailable.', 0, undefined, correlationId);
    }
  }

  async listUpcomingActivitiesWithFiles(): Promise<{ type: 'meeting' | 'event'; id: string }[]> {
    return asArray(await this.request('/scouts/upcoming/files'), 'upcoming activity files').map(item => {
      const value = asRecord(item, 'upcoming activity files');
      const type = value['type'];
      const id = value['id'];
      if ((type !== 'meeting' && type !== 'event') || typeof id !== 'string' || !/^\d{1,20}$/.test(id)) {
        throw new Error('Invalid upcoming activity files.');
      }
      return { type, id };
    });
  }

  async listUpcomingAtHome(): Promise<{ type: 'meeting' | 'event'; id: string; enabled: boolean | null }[]> {
    return asArray(await this.request('/scouts/upcoming/at-home'), 'upcoming at-home availability').map(item => {
      const value = asRecord(item, 'upcoming at-home availability');
      const type = value['type'];
      const id = value['id'];
      const enabled = value['enabled'];
      if ((type !== 'meeting' && type !== 'event') || typeof id !== 'string' || !/^\d{1,20}$/.test(id) ||
          (enabled !== null && typeof enabled !== 'boolean')) {
        throw new Error('Invalid upcoming at-home availability.');
      }
      return { type, id, enabled };
    });
  }

  async getUpcomingScoutsActivity(type: 'meeting' | 'event', id: string): Promise<UpcomingScoutsActivityDetail> {
    const value = asRecord(await this.request(`/scouts/upcoming/${type}/${encodeURIComponent(id)}`), 'Scouts activity detail');
    const activity = parseUpcomingActivity(value['activity']);
    if (activity.type !== type || activity.id !== id) throw new Error('Invalid Scouts activity detail.');
    const description = value['description'];
    if (description !== null && typeof description !== 'string') throw new Error('Invalid Scouts activity description.');
    const rawKitList = value['kitList'];
    let kitList: UpcomingScoutsActivityDetail['kitList'] = null;
    if (rawKitList !== null && rawKitList !== undefined) {
      if (activity.type !== 'event') throw new Error('Invalid Scouts activity kit list.');
      const kit = asRecord(rawKitList, 'Scouts kit list');
      const name = asString(kit['name'], 'kit list name');
      const instructions = kit['instructions'];
      if (!name.trim() || (instructions !== null && typeof instructions !== 'string')) {
        throw new Error('Invalid Scouts kit list.');
      }
      const items = asArray(kit['items'], 'Scouts kit list items').map((entry) => {
        const item = asRecord(entry, 'Scouts kit item');
        const heading = asString(item['heading'], 'kit item heading');
        const itemName = asString(item['name'], 'kit item name');
        const itemDescription = item['description'];
        const quantity = asNumber(item['quantity'], 'kit item quantity');
        if (!heading.trim() || !itemName.trim() || (itemDescription !== null && typeof itemDescription !== 'string') ||
            !Number.isSafeInteger(quantity) || quantity < 1) {
          throw new Error('Invalid Scouts kit item.');
        }
        return { heading, name: itemName, description: itemDescription, quantity };
      });
      kitList = { name, instructions, items };
    }
    const maximumAttendees = value['maximumAttendees'];
    const limitUnavailable = value['attendanceLimitUnavailable'];
    const oldResponse = maximumAttendees === undefined && limitUnavailable === undefined;
    if (!oldResponse && (typeof limitUnavailable !== 'boolean' ||
        (maximumAttendees !== null && (typeof maximumAttendees !== 'number' ||
          !Number.isSafeInteger(maximumAttendees) || maximumAttendees < 0)) ||
        (activity.type !== 'event' && (maximumAttendees !== null || limitUnavailable)) ||
        (maximumAttendees !== null && limitUnavailable))) {
      throw new Error('Invalid Scouts attendance limit.');
    }
    let bookingSettings: UpcomingScoutsActivityDetail['bookingSettings'] = null;
    if (value['bookingSettings'] !== undefined && value['bookingSettings'] !== null) {
      if (activity.type !== 'event') throw new Error('Invalid Scouts booking settings.');
      const settings = asRecord(value['bookingSettings'], 'Scouts booking settings');
      const deadline = settings['confirmationDeadline'];
      const available = settings['confirmationDeadlineAvailable'];
      const allowChanges = settings['allowChanges'];
      if (typeof available !== 'boolean' ||
          (deadline !== null && (typeof deadline !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(deadline) ||
            Number.isNaN(Date.parse(`${deadline}T00:00:00Z`)) ||
            new Date(`${deadline}T00:00:00Z`).toISOString().slice(0, 10) !== deadline)) ||
          (!available && deadline !== null) || (allowChanges !== null && typeof allowChanges !== 'boolean')) {
        throw new Error('Invalid Scouts booking settings.');
      }
      bookingSettings = { confirmationDeadline: deadline, confirmationDeadlineAvailable: available, allowChanges };
    }
    let atHome: UpcomingScoutsActivityDetail['atHome'] = null;
    const rawAtHome = value['atHome'];
    const atHomeUnavailable = value['atHomeUnavailable'];
    if (atHomeUnavailable !== undefined && typeof atHomeUnavailable !== 'boolean') {
      throw new Error('Invalid at-home availability.');
    }
    if (rawAtHome !== undefined && rawAtHome !== null) {
      if (activity.atHomeEnabled !== true || atHomeUnavailable === true) throw new Error('Invalid at-home details.');
      const home = asRecord(rawAtHome, 'at-home details');
      const introduction = home['introduction'];
      if (introduction !== null && typeof introduction !== 'string') throw new Error('Invalid at-home introduction.');
      const activities = parseProgrammeActivities(home['activities'], 'at-home');
      atHome = { introduction, activities };
    }
    return {
      activity, description, kitList, kitListUnavailable: activity.type === 'event' && rawKitList === undefined,
      maximumAttendees: typeof maximumAttendees === 'number' ? maximumAttendees : null,
      attendanceLimitUnavailable: oldResponse ? activity.type === 'event' : limitUnavailable === true, bookingSettings,
      atHome, atHomeUnavailable: atHomeUnavailable === true || (activity.atHomeEnabled === true && !atHome)
    };
  }

  async listScoutsFiles(): Promise<ScoutsSectionFile[]> {
    return asArray(await this.request('/scouts/files'), 'Scouts files').map(parseScoutsFile);
  }

  async getScoutsFile(id: string): Promise<Blob> {
    return downloadScoutsFile(`/scouts/files/${encodeURIComponent(id)}`);
  }

  async getMeetingSchedule(id: string): Promise<UpcomingMeetingSchedule> {
    const value = asRecord(await this.request(`/scouts/upcoming/meeting/${encodeURIComponent(id)}/schedule`), 'meeting schedule');
    const field = (name: string): string | null => {
      if (!Object.hasOwn(value, name)) throw new Error('Invalid meeting schedule.');
      return asNullableString(value[name], `meeting schedule ${name}`);
    };
    let staffing: UpcomingMeetingSchedule['staffing'] = null;
    if (value['staffing'] !== null) {
      const item = asRecord(value['staffing'], 'meeting staffing');
      const leaderName = item['leaderName'];
      const leaderNameAvailable = item['leaderNameAvailable'];
      const leaderNotes = item['leaderNotes'];
      const adultsRequired = item['adultsRequired'];
      const adultNotes = item['adultNotes'];
      if ((leaderName !== null && (typeof leaderName !== 'string' || !leaderName.trim())) ||
          typeof leaderNameAvailable !== 'boolean' || (!leaderNameAvailable && leaderName !== null) ||
          (leaderNotes !== null && typeof leaderNotes !== 'string') ||
          (adultNotes !== null && typeof adultNotes !== 'string') ||
          (adultsRequired !== null && (typeof adultsRequired !== 'number' || !Number.isSafeInteger(adultsRequired) || adultsRequired < 0))) {
        throw new Error('Invalid meeting staffing.');
      }
      staffing = { leaderName, leaderNameAvailable, leaderNotes, adultsRequired, adultNotes };
    }
    return {
      preparation: field('preparation'), startOfMeeting: field('startOfMeeting'), games: field('games'),
      activity: field('activity'), endOfMeeting: field('endOfMeeting'),
      activities: value['activities'] === null ? null : parseProgrammeActivities(value['activities'], 'programme'), staffing
    };
  }

  async listUpcomingScoutsFiles(type: 'meeting' | 'event', id: string): Promise<ScoutsSectionFile[]> {
    return asArray(await this.request(`/scouts/upcoming/${type}/${encodeURIComponent(id)}/files`), 'Scouts files').map(parseScoutsFile);
  }

  async getUpcomingScoutsFile(type: 'meeting' | 'event', id: string, fileId: string): Promise<Blob> {
    return downloadScoutsFile(`/scouts/upcoming/${type}/${encodeURIComponent(id)}/files/${encodeURIComponent(fileId)}`);
  }

  async listScoutsActivities(from?: string, to?: string, offset = 0, limit = 20): Promise<ScoutsActivitiesResponse> {
    const params = new URLSearchParams();
    if (from) params.set('from', from);
    if (to) params.set('to', to);
    params.set('offset', String(offset));
    params.set('limit', String(limit));
    const value = asRecord(await this.request(`/scouts/activities?${params.toString()}`), 'Scouts activities');
    return {
      items: asArray(value['items'], 'Scouts items').map((item) => this.parseScoutsActivity(item)),
      offset: asNumber(value['offset'], 'Scouts offset'),
      limit: asNumber(value['limit'], 'Scouts limit'),
      hasMore: value['hasMore'] === true
    };
  }

  async getScoutsActivity(type: 'meeting' | 'event', id: string): Promise<ScoutsActivity> {
    return this.parseScoutsActivity(
      await this.request(`/scouts/activities/${encodeURIComponent(type)}/${encodeURIComponent(id)}`)
    );
  }

  async getScoutsAttachment(type: 'meeting' | 'event', id: string, attachmentId: string): Promise<Blob> {
    const headers = new Headers({ Accept: '*/*' });
    const token = this.getAccessToken();
    if (token) headers.set('Authorization', `Bearer ${token}`);
    const stop = communicationStatus.start();
    try {
      const response = await fetch(
        `${apiBaseUrl}/scouts/activities/${encodeURIComponent(type)}/${encodeURIComponent(id)}/attachments/${encodeURIComponent(attachmentId)}`,
        { headers }
      );
      if (!response.ok) {
        await response.body?.cancel();
        throw new ApiRequestError(`Attachment request failed (${response.status}).`, response.status, response.headers.get('Retry-After') ?? undefined);
      }
      return await response.blob();
    } finally {
      stop();
    }
  }

  async listScoutsRss(): Promise<ScoutsRssResponse> {
    const value = asRecord(await this.request('/scouts/rss'), 'Scouts RSS');
    const items = asArray(value['items'], 'Scouts RSS items').map((item): ScoutsRssResponse['items'][number] => {
      const post = asRecord(item, 'Scouts RSS post');
      const url = new URL(asString(post['url'], 'RSS URL'));
      const published = asString(post['published'], 'RSS published');
      const dateKind = asString(post['dateKind'], 'RSS date kind');
      if (url.protocol !== 'https:' || url.username || url.password || Number.isNaN(Date.parse(published)) ||
          (dateKind !== 'published' && dateKind !== 'event')) {
        throw new Error('Invalid Scouts RSS post.');
      }
      return {
        source: asString(post['source'], 'RSS source'),
        title: asString(post['title'], 'RSS title'),
        published,
        url: url.toString(),
        dateKind
      };
    });
    const unavailableSources = asArray(value['unavailableSources'], 'unavailable RSS sources')
      .map((source) => asString(source, 'unavailable RSS source'));
    return { items, unavailableSources };
  }

  async listScoutScoreTerms(): Promise<ScoutScoreTerm[]> {
    return asArray(await this.request('/scouts/scores/terms'), 'Scout score terms').map(parseScoutScoreTerm);
  }

  async listScoutScoreReasons(): Promise<ScoutScoreReason[]> {
    return asArray(await this.request('/scouts/scores/reasons'), 'Scout score reasons').map(parseScoutScoreReason);
  }

  async getScoutScoreDashboard(termId?: string): Promise<ScoutScoreDashboard> {
    const query = termId ? `?termId=${encodeURIComponent(termId)}` : '';
    return parseScoutScoreDashboard(await this.request(`/scouts/scores${query}`));
  }

  async listScoutScoreMembers(): Promise<ScoutScoreMember[]> {
    return asArray(await this.request('/scouts/scores/members'), 'Scout score Members').map((input) => {
      const member = asRecord(input, 'Scout score Member');
      return {
        memberId: asString(member['memberId'], 'Member id'),
        name: asString(member['name'], 'Member name'),
        patrolId: asString(member['patrolId'], 'Patrol id'),
        patrolName: asString(member['patrolName'], 'Patrol name')
      };
    });
  }

  async getScoutRequestSummary(termId: string): Promise<ScoutRequestSummary> {
    const result = asRecord(
      await this.request(`/scouts/requests/summary?termId=${encodeURIComponent(termId)}`), 'Scout request summary');
    return {
      startDate: asDateString(result['startDate'], 'request term start date'),
      endDate: asDateString(result['endDate'], 'request term end date'),
      days: asArray(result['days'], 'request days').map((input) => {
        const day = asRecord(input, 'request day');
        return {
          date: asDateString(day['date'], 'request date'),
          visits: asNumber(day['visits'], 'visit count'),
          parentPortalVisits: asNumber(day['parentPortalVisits'], 'Parent Portal count')
        };
      }),
      sources: asArray(result['sources'], 'request sources').map((input) => {
        const source = asRecord(input, 'request source');
        return {
          source: source['source'] == null ? null : asString(source['source'], 'request source'),
          type: source['type'] == null ? null : asString(source['type'], 'request type'),
          count: asNumber(source['count'], 'source count')
        };
      })
    };
  }

  async listScoutRequests(query: ScoutRequestQuery): Promise<ScoutRequestPage> {
    const parameters = new URLSearchParams();
    for (const [name, value] of Object.entries(query)) {
      if (value !== undefined && value !== '') parameters.set(name, String(value));
    }
    const result = asRecord(await this.request(`/scouts/requests?${parameters}`), 'Scout request page');
    const text = (value: unknown, label: string) => value == null ? null : asString(value, label);
    const number = (value: unknown, label: string) => value == null ? null : asNumber(value, label);
    return {
      items: asArray(result['items'], 'Scout requests').map((input) => {
        const item = asRecord(input, 'Scout request');
        return {
          id: asNumber(item['id'], 'request id'),
          recordedAt: asDateString(item['recordedAt'], 'request time'),
          page: asString(item['page'], 'request page'),
          username: text(item['username'], 'request username'),
          source: text(item['source'], 'request source'),
          type: text(item['type'], 'request type'),
          parentPortal: asBoolean(item['parentPortal'], 'Parent Portal flag'),
          referrer: text(item['referrer'], 'request referrer'),
          statusCode: number(item['statusCode'], 'request status'),
          durationMs: number(item['durationMs'], 'request duration'),
          browser: asString(item['browser'], 'request browser')
        };
      }),
      page: asNumber(result['page'], 'request page number'),
      pageSize: asNumber(result['pageSize'], 'request page size'),
      totalCount: asNumber(result['totalCount'], 'request count')
    };
  }

  async listScoutScores(query: ScoutScoreManagementQuery): Promise<ScoutScoreManagementPage> {
    const parameters = new URLSearchParams({
      page: String(query.page),
      pageSize: String(query.pageSize),
      sortBy: query.sortBy,
      sortDirection: query.sortDirection
    });
    if (query.termId) parameters.set('termId', query.termId);
    if (query.score !== undefined) parameters.set('score', String(query.score));
    if (query.reasonId) parameters.set('reasonId', query.reasonId);
    if (query.enteredBy) parameters.set('enteredBy', query.enteredBy);
    const result = asRecord(await this.request(`/scouts/scores/manage?${parameters}`), 'Scout score management page');
    return {
      items: asArray(result['items'], 'managed scores').map(parseScoutScoreManagementItem),
      page: asNumber(result['page'], 'management page'),
      pageSize: asNumber(result['pageSize'], 'management page size'),
      totalCount: asNumber(result['totalCount'], 'managed score count')
    };
  }

  async getScoutScore(id: string): Promise<ScoutScoreManagementItem> {
    return parseScoutScoreManagementItem(await this.request(`/scouts/scores/manage/${encodeURIComponent(id)}`));
  }

  async addScoutScore(request: CreateScoutScoreRequest): Promise<ScoutScoreManagementItem> {
    return parseScoutScoreManagementItem(await this.request('/scouts/scores', {
      method: 'POST',
      body: JSON.stringify(request)
    }));
  }

  async previewScoutScoreImport(file: File): Promise<ScoutScoreImportPreview> {
    const body = new FormData();
    body.append('file', file);
    return parseScoutScoreImportPreview(await this.request('/scouts/scores/import/preview', {
      method: 'POST',
      body
    }));
  }

  async commitScoutScoreImport(request: CommitScoutScoreImportRequest): Promise<{ createdCount: number; skippedCount: number }> {
    const result = asRecord(await this.request('/scouts/scores/import', {
      method: 'POST',
      body: JSON.stringify(request)
    }), 'score import result');
    return {
      createdCount: asNumber(result['createdCount'], 'import created count'),
      skippedCount: asNumber(result['skippedCount'], 'import skipped count')
    };
  }

  async previewScoutAttendance(date: string): Promise<ScoutAttendancePreview> {
    const result = asRecord(await this.request(`/scouts/scores/attendance/preview?date=${encodeURIComponent(date)}`), 'attendance preview');
    return {
      date: asString(result['date'], 'attendance date'),
      revision: asString(result['revision'], 'attendance revision'),
      rows: asArray(result['rows'], 'attendance rows').map(item => {
        const row = asRecord(item, 'attendance row');
        const mark = row['mark'];
        if (mark !== null && mark !== 'Yes' && mark !== 'No' && mark !== 'Absent') {
          throw new Error('Invalid attendance mark response.');
        }
        const present = row['present'] === null ? null : asBoolean(row['present'], 'attendance status');
        if (present !== (mark === 'Yes' ? true : mark === null ? false : null)) {
          throw new Error('Invalid attendance status response.');
        }
        return {
          memberId: asString(row['memberId'], 'attendance Member id'),
          name: asString(row['name'], 'attendance Member name'),
          patrolName: asString(row['patrolName'], 'attendance Patrol name'),
          present,
          mark,
          alreadyScored: asBoolean(row['alreadyScored'], 'attendance existing score')
        };
      })
    };
  }

  async commitScoutAttendance(date: string, revision: string): Promise<{ createdCount: number; skippedCount: number }> {
    const result = asRecord(await this.request('/scouts/scores/attendance', {
      method: 'POST', body: JSON.stringify({ date, revision })
    }), 'attendance result');
    return {
      createdCount: asNumber(result['createdCount'], 'attendance created count'),
      skippedCount: asNumber(result['skippedCount'], 'attendance skipped count')
    };
  }

  async deleteScoutScore(id: string): Promise<void> {
    await this.request(`/scouts/scores/${encodeURIComponent(id)}`, { method: 'DELETE' });
  }

  async bulkDeleteScoutScores(ids: string[]): Promise<void> {
    await this.request('/scouts/scores/bulk-delete', {
      method: 'POST',
      body: JSON.stringify({ ids })
    });
  }

  async toggleScoutScoresDisplayed(ids: string[]): Promise<void> {
    await this.request('/scouts/scores/toggle-displayed', {
      method: 'POST',
      body: JSON.stringify({ ids })
    });
  }

  async listScoutMessages(): Promise<ScoutMessage[]> {
    return asArray(await this.request('/scouts/messages'), 'Scout messages').map(parseScoutMessage);
  }

  async listManagedScoutMessages(page: number): Promise<ScoutMessagePage> {
    const result = asRecord(await this.request(`/scouts/messages/manage?page=${page}&pageSize=15`), 'message page');
    return {
      items: asArray(result['items'], 'message page items').map(parseScoutMessage),
      page: asNumber(result['page'], 'message page number'),
      pageSize: asNumber(result['pageSize'], 'message page size'),
      totalCount: asNumber(result['totalCount'], 'message total count')
    };
  }

  async addScoutMessage(request: CreateScoutMessage): Promise<ScoutMessage> {
    return parseScoutMessage(await this.request('/scouts/messages', { method: 'POST', body: JSON.stringify(request) }));
  }

  async deleteScoutMessages(ids: string[]): Promise<void> {
    await this.request('/scouts/messages/bulk-delete', { method: 'POST', body: JSON.stringify({ ids }) });
  }

  private async request(path: string, init: RequestInit = {}): Promise<unknown> {
    const stop = communicationStatus.start();
    try {
      const response = await this.requestResponse(path, init);
      if (response.status === 204) return undefined;
      return await response.json();
    } finally {
      stop();
    }
  }

  private async requestResponse(path: string, init: RequestInit = {}): Promise<Response> {
    const headers = new Headers(init.headers);
    if (!headers.has('Accept')) headers.set('Accept', 'application/json');
    if (init.body !== undefined && !(init.body instanceof FormData)) {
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
      const details = typeof error['details'] === 'object' && error['details'] !== null
        ? asRecord(error['details'], 'error details') : {};
      const correlationId = typeof details['correlationId'] === 'string' ? details['correlationId'] : undefined;
      throw new ApiRequestError(message, response.status, response.headers.get('Retry-After') ?? undefined, correlationId);
    }

    return response;
  }

  private getAccessToken(): string | null {
    return getAccessToken();
  }

  private parseScoutsActivity(value: unknown): ScoutsActivity {
    const activity = asRecord(value, 'Scouts activity');
    const type = asString(activity['type'], 'Scouts activity type');
    if (type !== 'meeting' && type !== 'event') {
      throw new Error('Invalid Scouts activity type in API response.');
    }
    const rawAttachments = asArray(activity['attachments'], 'Scouts attachments');
    const attachments: ScoutsAttachment[] = rawAttachments.map((item) => {
      const attachment = asRecord(item, 'Scouts attachment');
      return {
        id: asString(attachment['id'], 'attachment id'),
        name: asString(attachment['name'], 'attachment name'),
        type: asString(attachment['type'], 'attachment type'),
        sizeBytes: asNumber(attachment['sizeBytes'], 'attachment size')
      };
    });
    return {
      id: asString(activity['id'], 'Scouts activity id'),
      type,
      title: asString(activity['title'], 'Scouts activity title'),
      start: asString(activity['start'], 'Scouts activity start'),
      status: asString(activity['status'], 'Scouts activity status'),
      location: asString(activity['location'], 'Scouts activity location'),
      description: typeof activity['description'] === 'string' ? activity['description'] : null,
      attachments
    };
  }

  private toAccount(account: AccountDto): Account {
    return {
      id: account.id,
      username: account.username,
      email: account.email,
      role: account.role,
      status: account.status,
      hasScoutsRole: account.hasScoutsRole,
      hasScoutingRole: account.hasScoutingRole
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
