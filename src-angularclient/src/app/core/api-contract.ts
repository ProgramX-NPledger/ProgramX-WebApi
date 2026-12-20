export type UserRole = 'normal' | 'admin';
export type AccountStatus = 'Active' | 'Suspended';
export type ServiceStatus = 'Available' | 'Restricted';
export type ServiceAudience = 'All users' | 'Normal users' | 'Administrators';
export type PreviewDataState = 'data' | 'loading' | 'empty' | 'error';

export interface UserIdentity {
  username: string;
  email: string;
  role: UserRole;
}

export interface HomeService {
  id: string;
  name: string;
  owner: string;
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

export interface ApiClient {
  readonly previewState: PreviewDataState;
  setPreviewState(state: PreviewDataState): void;
  getHealth(): Promise<HealthResponse>;
  getCurrentUser(): Promise<UserIdentity | null>;
  signIn(request: SignInRequest): Promise<UserIdentity>;
  signOut(): Promise<void>;
  getHome(): Promise<HomeResponse>;
  listAccounts(): Promise<Account[]>;
  provisionAccount(request: CreateAccountRequest): Promise<Account>;
  createAccount(request: CreateAccountRequest): Promise<Account>;
  updateAccountRole(id: string, role: UserRole): Promise<Account>;
  updateAccountStatus(id: string, status: AccountStatus): Promise<Account>;
  listServices(): Promise<ServiceEntry[]>;
  updateService(id: string, update: Pick<ServiceEntry, 'name' | 'displayOrder' | 'audience'>): Promise<ServiceEntry>;
}
