import { Component, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  LucideCircleX,
  LucideInbox,
  LucidePlus,
  LucideRefreshCw,
  LucideSave,
  LucideSettings2,
  LucideUsers
} from '@lucide/angular';
import { api } from '../../core/api';
import type { Account, AccountStatus, OsmStatus, ServiceAudience, ServiceEntry, UserRole } from '../../core/api-contract';
import { StatusIndicatorComponent } from '../../shared/status-indicator.component';

type AdminTab = 'accounts' | 'services';
type LoadState = 'loading' | 'error' | 'empty' | 'data';

@Component({
  selector: 'app-administration-page',
  imports: [
    FormsModule,
    DatePipe,
    StatusIndicatorComponent,
    LucideCircleX,
    LucideInbox,
    LucidePlus,
    LucideRefreshCw,
    LucideSave,
    LucideSettings2,
    LucideUsers
  ],
  template: `
    <div class="page-content">
      <div class="page-heading">
        <div>
          <h1>Protected Administration</h1>
          <p>Manage accounts, roles, and the service catalog.</p>
        </div>
        @if (tab() === 'accounts') {
          <button class="btn btn-primary" type="button" (click)="provisionOpen.update((open) => !open)">
            <svg lucidePlus [size]="17" aria-hidden="true"></svg>
            Provision account
          </button>
        }
      </div>

      <div class="section-heading mt-0">
        <div class="flex items-center gap-3">
          <span class="section-icon">
            @if (tab() === 'accounts') {
              <svg lucideUsers [size]="19" aria-hidden="true"></svg>
            } @else {
              <svg lucideSettings2 [size]="19" aria-hidden="true"></svg>
            }
          </span>
          <div>
            <h2>Administration</h2>
            <p>Changes apply to the live service catalog.</p>
          </div>
        </div>
        <span class="badge badge-outline">Program.X platform</span>
      </div>

      @if (provisionOpen()) {
        <section class="card mb-5 border border-base-300 bg-base-100 shadow-sm" aria-labelledby="provision-heading">
          <div class="card-body">
            <div class="section-heading mt-0">
              <div>
                <h2 id="provision-heading">Provision an account</h2>
                <p>New accounts start with the normal role.</p>
              </div>
              <button class="btn btn-ghost btn-sm" type="button" (click)="provisionOpen.set(false)">Cancel</button>
            </div>
            <form class="grid gap-4 md:grid-cols-4" (ngSubmit)="createAccount()">
              <label class="form-control">
                <span class="label-text mb-1 font-semibold">Username</span>
                <input class="input input-bordered" name="newUsername" [(ngModel)]="newUsername" required minlength="3" autocomplete="off">
              </label>
              <label class="form-control">
                <span class="label-text mb-1 font-semibold">Email</span>
                <input class="input input-bordered" name="newEmail" [(ngModel)]="newEmail" type="email" required>
              </label>
              <label class="form-control">
                <span class="label-text mb-1 font-semibold">Temporary password</span>
                <input class="input input-bordered" name="newPassword" [(ngModel)]="newPassword" type="password" required minlength="8">
              </label>
              <div class="flex items-end">
                <button class="btn btn-primary w-full" type="submit" [disabled]="saving()">
                  <svg lucidePlus [size]="16" aria-hidden="true"></svg>
                  {{ saving() ? 'Creating…' : 'Create account' }}
                </button>
              </div>
            </form>
            @if (actionError()) {
              <p class="mt-3 text-sm text-error" role="alert">{{ actionError() }}</p>
            }
          </div>
        </section>
      }

      <div class="admin-tabs" role="tablist" aria-label="Administration sections">
        <button class="admin-tab" [class.active]="tab() === 'accounts'" type="button" role="tab" [attr.aria-selected]="tab() === 'accounts'" (click)="selectTab('accounts')">Accounts</button>
        <button class="admin-tab" [class.active]="tab() === 'services'" type="button" role="tab" [attr.aria-selected]="tab() === 'services'" (click)="selectTab('services')">Services</button>
      </div>

      <section class="card mb-5 border border-base-300 bg-base-100 shadow-sm" aria-labelledby="osm-heading">
        <div class="card-body">
          <h2 id="osm-heading">Online Scout Manager</h2>
          <p>Authorize ProgramX to read the Scouts programme, events, and Member data needed for score entry.</p>
          <div class="text-sm">
            <p>OSM connection:
              @if (osmStatusLoading()) {
                <app-status-indicator status="checking" label="Checking…" />
              } @else if (osmStatus(); as status) {
                <app-status-indicator [status]="status.health" [label]="status.health === 'healthy' ? 'Healthy' : 'Unhealthy'" />
              } @else {
                <app-status-indicator status="unavailable" label="Unavailable" />
              }
            </p>
            <p>Most recently cached item:
              @if (osmStatusLoading()) {
                Checking…
              } @else if (osmStatus(); as status) {
                @if (status.latestCachedAt; as cachedAt) { <time [attr.datetime]="cachedAt">{{ cachedAt | date:'medium' }}</time> } @else { No items cached. }
              } @else {
                Unavailable.
              }
            </p>
            <p>Granted scopes:
              @if (osmStatusLoading()) {
                Checking…
              } @else if (osmStatus(); as status) {
                @if (status.grantedScopes; as scopes) { {{ scopes.join(', ') }} } @else { Unavailable for the current authorization. }
              } @else {
                Unavailable.
              }
            </p>
            <p>Scopes configured for the next connection:
              @if (osmStatusLoading()) {
                Checking…
              } @else if (osmStatus(); as status) {
                @if (status.requestedScopes; as scopes) { {{ scopes.join(', ') }} } @else { Unavailable; check the OSM scopes configuration. }
              } @else {
                Unavailable.
              }
            </p>
            <p>Changes to requested scopes require reconnecting OSM.</p>
          </div>
          @if (!osmStatusLoading() && osmStatusError()) { <p class="text-sm text-error" role="alert">OSM status unavailable. {{ osmStatusError() }}</p> }
          <div class="flex flex-wrap gap-2">
            <button class="btn btn-outline btn-sm" type="button" (click)="authorizeOsm()" [disabled]="osmAuthorizing()">
              {{ osmAuthorizing() ? 'Connecting…' : 'Connect OSM' }}
            </button>
            <button class="btn btn-outline btn-sm" type="button" (click)="flushOsmCache()" [disabled]="osmFlushing()">
              {{ osmFlushing() ? 'Flushing…' : 'Flush OSM cache' }}
            </button>
            <button class="btn btn-outline btn-sm" type="button" (click)="loadOsmStatus()" [disabled]="osmStatusLoading() || osmFlushing()">Check status</button>
          </div>
          @if (osmError()) { <p class="text-sm text-error" role="alert">{{ osmError() }}</p> }
          @if (osmCacheMessage()) { <p class="text-sm" role="status">{{ osmCacheMessage() }}</p> }
          @if (osmCacheError()) { <p class="text-sm text-error" role="alert">{{ osmCacheError() }}</p> }
        </div>
      </section>

      @if (state() === 'loading') {
        <div class="skeleton h-12 w-full mb-3"></div>
        <div class="skeleton h-64 w-full"></div>
      } @else if (state() === 'error') {
        <div role="alert" class="alert alert-error">
          <svg lucideCircleX [size]="22" aria-hidden="true"></svg>
          <div>
            <h2 class="font-bold">Administration data could not be loaded</h2>
            <p>{{ errorMessage() }}</p>
          </div>
          <button class="btn btn-sm" type="button" (click)="load()">
            <svg lucideRefreshCw [size]="15" aria-hidden="true"></svg>
            Retry
          </button>
        </div>
      } @else if (isEmpty()) {
        <div class="empty-state card">
          <svg lucideInbox aria-hidden="true"></svg>
          <div>
            <h2>{{ tab() === 'accounts' ? 'No accounts yet' : 'No services yet' }}</h2>
            <p>{{ tab() === 'accounts' ? 'Provision the first account.' : 'The service catalog is ready for its first entry.' }}</p>
            @if (tab() === 'accounts') {
              <button class="btn btn-primary btn-sm" type="button" (click)="provisionOpen.set(true)">
                <svg lucidePlus [size]="16" aria-hidden="true"></svg>
                Provision account
              </button>
            }
          </div>
        </div>
      } @else if (tab() === 'accounts') {
        <div class="admin-table-wrap rounded-box">
          <table class="table admin-table">
            <thead>
              <tr><th>Username</th><th>Email</th><th>Role</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              @for (account of accounts(); track account.id) {
                <tr>
                  <td><span class="account-name">{{ account.username }}</span></td>
                  <td>{{ account.email }}</td>
                  <td>
                    <span class="badge badge-outline">{{ account.role }}</span>
                    @if (account.hasScoutsRole) { <span class="badge badge-outline">scouts</span> }
                    @if (account.hasScoutingRole) { <span class="badge badge-outline">scouting</span> }
                  </td>
                  <td>
                    <span class="badge status-badge" [class.badge-success]="account.status === 'Active'" [class.badge-warning]="account.status === 'Suspended'">
                      {{ account.status }}
                    </span>
                  </td>
                  <td>
                    <div class="action-row">
                      <button class="btn btn-ghost btn-xs" type="button" (click)="toggleRole(account)">
                        {{ account.role === 'admin' ? 'Set normal' : 'Make admin' }}
                      </button>
                      <button class="btn btn-ghost btn-xs" type="button" (click)="toggleScoutsRole(account)">
                        {{ account.hasScoutsRole ? 'Remove Scouts' : 'Grant Scouts' }}
                      </button>
                      <button class="btn btn-ghost btn-xs" type="button" (click)="toggleScoutingRole(account)">
                        {{ account.hasScoutingRole ? 'Remove Scouting' : 'Grant Scouting' }}
                      </button>
                      <button class="btn btn-outline btn-xs" type="button" (click)="toggleStatus(account)">
                        {{ account.status === 'Active' ? 'Suspend' : 'Reactivate' }}
                      </button>
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <div class="admin-table-wrap rounded-box">
          <table class="table admin-table">
            <thead>
              <tr><th>Service</th><th>Display order</th><th>Audience</th><th>Status</th><th>Action</th></tr>
            </thead>
            <tbody>
              @for (service of services(); track service.id) {
                <tr>
                  <td><input #serviceName class="input input-bordered input-sm min-w-40" type="text" [value]="service.name" [attr.aria-label]="'Name for ' + service.name"></td>
                  <td><input #displayOrder class="input input-bordered input-sm w-24" type="number" min="1" [value]="service.displayOrder" [attr.aria-label]="'Display order for ' + service.name"></td>
                  <td>
                    <select #audience class="select select-bordered select-sm min-w-36" [value]="service.audience" [attr.aria-label]="'Audience for ' + service.name">
                      <option value="All users">All users</option>
                      <option value="Normal users">Normal users</option>
                      <option value="Administrators">Administrators</option>
                    </select>
                  </td>
                  <td><span class="badge status-badge" [class.badge-success]="service.status === 'Available'" [class.badge-warning]="service.status === 'Restricted'">{{ service.status }}</span></td>
                  <td>
                    <button class="btn btn-ghost btn-sm" type="button" (click)="saveService(service, serviceName.value, displayOrder.value, audience.value)" [disabled]="saving()">
                      <svg lucideSave [size]="15" aria-hidden="true"></svg>
                      Save
                    </button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
      @if (actionError() && !provisionOpen()) {
        <p class="mt-3 text-sm text-error" role="alert">{{ actionError() }}</p>
      }
    </div>
  `
})
export class AdministrationPageComponent implements OnInit {
  protected readonly accounts = signal<Account[]>([]);
  protected readonly services = signal<ServiceEntry[]>([]);
  protected readonly tab = signal<AdminTab>('accounts');
  protected readonly state = signal<LoadState>('loading');
  protected readonly provisionOpen = signal(false);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal('');
  protected readonly actionError = signal('');
  protected readonly osmAuthorizing = signal(false);
  protected readonly osmError = signal('');
  protected readonly osmFlushing = signal(false);
  protected readonly osmCacheMessage = signal('');
  protected readonly osmCacheError = signal('');
  protected readonly osmStatus = signal<OsmStatus | null>(null);
  protected readonly osmStatusLoading = signal(true);
  protected readonly osmStatusError = signal('');
  private osmStatusVersion = 0;
  protected newUsername = '';
  protected newEmail = '';
  protected newPassword = '';

  ngOnInit(): void {
    void this.load();
    void this.loadOsmStatus();
  }

  protected async loadOsmStatus(): Promise<void> {
    const version = ++this.osmStatusVersion;
    this.osmStatusLoading.set(true);
    this.osmStatusError.set('');
    try {
      const status = await api.getOsmStatus();
      if (version === this.osmStatusVersion) this.osmStatus.set(status);
    } catch (error) {
      if (version === this.osmStatusVersion) {
        this.osmStatus.set(null);
        this.osmStatusError.set(error instanceof Error ? error.message : 'Please try again.');
      }
    } finally {
      if (version === this.osmStatusVersion) this.osmStatusLoading.set(false);
    }
  }

  protected async authorizeOsm(): Promise<void> {
    this.osmError.set('');
    this.osmAuthorizing.set(true);
    try {
      window.location.assign(await api.startOsmAuthorization());
    } catch (error) {
      this.osmError.set(error instanceof Error ? error.message : 'OSM authorization could not be started.');
      this.osmAuthorizing.set(false);
    }
  }

  protected async flushOsmCache(): Promise<void> {
    this.osmCacheMessage.set('');
    this.osmCacheError.set('');
    this.osmFlushing.set(true);
    try {
      await api.flushOsmCache();
      this.osmCacheMessage.set('OSM cache cleared. Data will be reloaded when requested.');
      await this.loadOsmStatus();
    } catch (error) {
      this.osmCacheError.set(error instanceof Error ? error.message : 'OSM cache could not be cleared.');
    } finally {
      this.osmFlushing.set(false);
    }
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    this.errorMessage.set('');
    this.actionError.set('');
    try {
      const [accounts, services] = await Promise.all([api.listAccounts(), api.listServices()]);
      this.accounts.set(accounts);
      this.services.set(services);
      this.state.set(accounts.length === 0 && services.length === 0 ? 'empty' : 'data');
    } catch (error) {
      this.errorMessage.set(error instanceof Error ? error.message : 'Please try again in a moment.');
      this.state.set('error');
    }
  }

  protected selectTab(tab: AdminTab): void {
    this.tab.set(tab);
    this.actionError.set('');
    if (this.state() === 'data' && (tab === 'accounts' ? this.accounts().length : this.services().length) === 0) {
      this.state.set('empty');
    } else if (this.state() === 'empty' && (tab === 'accounts' ? this.accounts().length : this.services().length) > 0) {
      this.state.set('data');
    }
  }

  protected isEmpty(): boolean {
    if (this.state() === 'empty') {
      return true;
    }
    return this.state() === 'data' && (this.tab() === 'accounts' ? this.accounts().length === 0 : this.services().length === 0);
  }

  protected async createAccount(): Promise<void> {
    this.actionError.set('');
    this.saving.set(true);
    try {
      const created = await api.provisionAccount({
        username: this.newUsername.trim(),
        email: this.newEmail.trim(),
        password: this.newPassword
      });
      this.accounts.update((accounts) => [...accounts, created]);
      this.newUsername = '';
      this.newEmail = '';
      this.newPassword = '';
      this.provisionOpen.set(false);
      this.state.set('data');
    } catch (error) {
      this.actionError.set(error instanceof Error ? error.message : 'Account could not be created.');
    } finally {
      this.saving.set(false);
    }
  }

  protected async toggleRole(account: Account): Promise<void> {
    const role: UserRole = account.role === 'admin' ? 'normal' : 'admin';
    await this.updateAccount(() => api.updateAccountRole(account.id, role));
  }

  protected async toggleScoutsRole(account: Account): Promise<void> {
    await this.updateAccount(() => api.updateAccountScoutsRole(account.id, !account.hasScoutsRole));
  }

  protected async toggleScoutingRole(account: Account): Promise<void> {
    await this.updateAccount(() => api.updateAccountScoutingRole(account.id, !account.hasScoutingRole));
  }

  protected async toggleStatus(account: Account): Promise<void> {
    const status: AccountStatus = account.status === 'Active' ? 'Suspended' : 'Active';
    await this.updateAccount(() => api.updateAccountStatus(account.id, status));
  }

  protected async saveService(service: ServiceEntry, nameValue: string, orderValue: string, audienceValue: string): Promise<void> {
    const displayOrder = Number(orderValue);
    const audiences: ServiceAudience[] = ['All users', 'Normal users', 'Administrators'];
    const audience = audiences.find((entry) => entry === audienceValue);
    if (!nameValue.trim() || !Number.isInteger(displayOrder) || displayOrder < 1 || !audience) {
      this.actionError.set('Enter a service name, choose a display order of 1 or higher, and select a valid audience.');
      return;
    }
    this.saving.set(true);
    this.actionError.set('');
    try {
      const updated = await api.updateService(service.id, {
        name: nameValue.trim(),
        displayOrder,
        audience
      });
      this.services.update((services) => services.map((entry) => entry.id === updated.id ? updated : entry));
    } catch (error) {
      this.actionError.set(error instanceof Error ? error.message : 'Service could not be updated.');
    } finally {
      this.saving.set(false);
    }
  }

  private async updateAccount(update: () => Promise<Account>): Promise<void> {
    this.actionError.set('');
    try {
      const updated = await update();
      this.accounts.update((accounts) => accounts.map((entry) => entry.id === updated.id ? updated : entry));
    } catch (error) {
      this.actionError.set(error instanceof Error ? error.message : 'Account could not be updated.');
    }
  }
}
