import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  LucideArrowRight,
  LucideArrowUpRight,
  LucideAward,
  LucideBookOpen,
  LucideCircleX,
  LucideCompass,
  LucideHouse,
  LucideInbox,
  LucideLayers,
  LucideMap,
  LucideRefreshCw,
  LucideShieldCheck
} from '@lucide/angular';
import { api } from '../../core/api';
import type { HealthResponse, HomeService, UserIdentity } from '../../core/api-contract';
import { ApiRequestError } from '../../core/live-api';
import { ScoutsDashboardComponent } from '../scouts/scouts-dashboard.component';
import { GithubStatusComponent } from './github-status.component';
import { StatusIndicatorComponent } from '../../shared/status-indicator.component';

type LoadState = 'loading' | 'error' | 'empty' | 'data';

@Component({
  selector: 'app-home-page',
  imports: [
    RouterLink,
    ScoutsDashboardComponent,
    GithubStatusComponent,
    StatusIndicatorComponent,
    LucideArrowRight,
    LucideArrowUpRight,
    LucideAward,
    LucideBookOpen,
    LucideCircleX,
    LucideCompass,
    LucideHouse,
    LucideInbox,
    LucideLayers,
    LucideMap,
    LucideRefreshCw,
    LucideShieldCheck
  ],
  template: `
    @if (scoutsMode()) {
      <app-scouts-dashboard />
    } @else {
    <div class="page-content">
      @if (state() === 'loading') {
        <div class="page-heading">
          <div class="skeleton h-8 w-64"></div>
          <div class="skeleton h-10 w-32"></div>
        </div>
        <div class="skeleton h-56 w-full rounded-2xl"></div>
        <div class="section-heading"><div class="skeleton h-6 w-40"></div></div>
        <div class="skeleton-row">
          @for (card of [1, 2, 3]; track card) {
            <div class="skeleton-card card">
              <div class="skeleton h-10 w-10 rounded-xl"></div>
              <div class="skeleton h-5 w-32"></div>
              <div class="skeleton h-4 w-44"></div>
            </div>
          }
        </div>
      } @else if (state() === 'error') {
        <div role="alert" class="alert alert-error error-alert">
          <svg lucideCircleX [size]="22" aria-hidden="true"></svg>
          <div>
            <h2 class="font-bold">Home is temporarily unavailable</h2>
            <p>{{ errorMessage() }}</p>
          </div>
          <button class="btn btn-sm" type="button" (click)="load()">
            <svg lucideRefreshCw [size]="15" aria-hidden="true"></svg>
            Try again
          </button>
        </div>
      } @else {
        <section class="hero-panel" aria-labelledby="welcome-heading">
          <svg class="hero-mesh" aria-hidden="true" viewBox="0 0 800 400" preserveAspectRatio="none">
            <defs>
              <radialGradient id="hero-accent" cx="0%" cy="0%" r="80%">
                <stop offset="0%" stop-color="#55c5b2" stop-opacity=".55"></stop>
                <stop offset="100%" stop-color="#55c5b2" stop-opacity="0"></stop>
              </radialGradient>
              <radialGradient id="hero-primary" cx="100%" cy="100%" r="80%">
                <stop offset="0%" stop-color="#8da7ef" stop-opacity=".55"></stop>
                <stop offset="100%" stop-color="#8da7ef" stop-opacity="0"></stop>
              </radialGradient>
            </defs>
            <rect width="800" height="400" fill="url(#hero-accent)"></rect>
            <rect width="800" height="400" fill="url(#hero-primary)"></rect>
          </svg>
          <div class="hero-copy">
            <p class="eyebrow">Program.X platform</p>
            <h1 id="welcome-heading">Welcome, {{ identity()?.username ?? 'Guest' }}</h1>
          </div>
          <div class="hero-actions">
            @if (identity()) {
              <a class="btn btn-primary bg-white text-[#3557a6] hover:bg-slate-100" href="#service-catalog">
                <svg lucideLayers [size]="17" aria-hidden="true"></svg>
                Explore applications
              </a>
              <a class="btn btn-ghost border border-white/40 text-white hover:bg-white/10" routerLink="/administration">
                <svg lucideArrowUpRight [size]="17" aria-hidden="true"></svg>
                Administration
              </a>
            } @else {
              <a class="btn btn-primary bg-white text-[#3557a6] hover:bg-slate-100" routerLink="/signin">Sign in</a>
            }
          </div>
        </section>

        <section class="home-context card" aria-label="Current profile context">
          <div class="context-caption">
            <span class="section-icon"><svg lucideMap [size]="18" aria-hidden="true"></svg></span>
            <div>
              <strong>{{ identity()?.username ?? 'Guest' }} · {{ identity()?.role ?? 'visitor' }}</strong>
              <p>{{ identity() ? 'Signed in' : 'Not signed in' }}</p>
            </div>
          </div>
          <span class="badge badge-outline">Current context</span>
        </section>

        @if (identity()) {
        <section class="access-card card" aria-labelledby="access-heading">
          <div class="access-card-heading">
            <span class="section-icon"><svg lucideShieldCheck [size]="18" aria-hidden="true"></svg></span>
            <div>
              <h2 id="access-heading">Your access</h2>
            </div>
          </div>
          <h3 class="access-roles-heading">Roles</h3>
          <div class="access-role-list" aria-label="Roles">
            @for (role of roles(); track role) {
              <span class="badge badge-outline access-role">{{ role }}</span>
            }
          </div>
        </section>

        <section id="service-catalog" aria-labelledby="services-heading">
          <div class="section-heading">
            <div>
              <h2 id="services-heading">Your applications</h2>
              <p>Applications available to your account</p>
            </div>
            <a class="btn btn-ghost btn-sm" routerLink="/administration">
              Application settings <svg lucideArrowRight [size]="15" aria-hidden="true"></svg>
            </a>
          </div>
          @if (state() === 'empty' || services().length === 0) {
            <div class="empty-state card">
              <svg lucideInbox aria-hidden="true"></svg>
              <div>
                <h2>No applications are available yet</h2>
                <p>Your administrator can add applications to the catalog.</p>
                <a class="btn btn-primary btn-sm" routerLink="/administration">
                  Open administration <svg lucideArrowRight [size]="15" aria-hidden="true"></svg>
                </a>
              </div>
            </div>
          } @else {
            <div class="service-grid">
              @for (service of services(); track service.id) {
                <article class="service-card card">
                  <div class="card-body">
                    <div class="service-title">
                      <div>
                        <div class="service-icon">
                          @if (service.id === 'home') {
                            <svg lucideHouse [size]="19" aria-hidden="true"></svg>
                          } @else if (service.id === 'scout-programme') {
                            <svg lucideCompass [size]="19" aria-hidden="true"></svg>
                          } @else {
                            <svg lucideAward [size]="19" aria-hidden="true"></svg>
                          }
                        </div>
                      </div>
                      <span class="badge status-badge" [class.badge-success]="service.status === 'Available'" [class.badge-warning]="service.status === 'Restricted'">
                        {{ service.status }}
                      </span>
                    </div>
                    <h3>{{ service.friendlyName }}</h3>
                    <p class="service-owner">{{ service.name }}</p>
                    <div class="card-actions justify-end">
                      <button class="btn btn-ghost btn-sm" type="button" [disabled]="service.status === 'Restricted'">
                        {{ service.status === 'Available' ? 'Open application' : 'Access restricted' }}
                        <svg lucideArrowUpRight [size]="15" aria-hidden="true"></svg>
                      </button>
                    </div>
                  </div>
                </article>
              }
            </div>
          }
        </section>

        <div class="mt-7 flex items-center gap-2 text-xs text-base-content/60">
          <svg lucideBookOpen [size]="15" aria-hidden="true"></svg>
          <span>Applications and access are managed by your administrator.</span>
        </div>
        } @else if (sessionExpired()) {
          <p role="status">Your session has expired. Please sign in again.</p>
        }
      }
      <section class="health-panel card" aria-labelledby="health-heading">
        <div class="health-heading">
          <h2 id="health-heading">Health check</h2>
          <button class="btn btn-ghost btn-sm" type="button" [disabled]="healthState() === 'loading'" (click)="loadHealth()">
            <svg lucideRefreshCw [size]="15" aria-hidden="true"></svg> Refresh
          </button>
        </div>
        @if (healthState() === 'loading' || healthState() === 'idle') {
          <p role="status"><app-status-indicator status="checking" label="Checking health…" /></p>
        } @else if (healthState() === 'error') {
          <p role="alert"><app-status-indicator status="unavailable" label="Health check unavailable. Please try again." /></p>
        } @else if (health(); as result) {
          <dl>
            <div><dt>Overall</dt><dd role="status"><app-status-indicator [status]="result.status" [label]="result.status === 'healthy' ? 'Healthy' : 'Unhealthy'" /></dd></div>
            <div><dt>API</dt><dd><app-status-indicator status="reachable" label="Reachable" /></dd></div>
            @for (component of healthComponents(); track component.name) {
              <div><dt>{{ component.name }}</dt><dd><app-status-indicator [status]="component.status" /></dd></div>
            }
          </dl>
        }
      </section>
      <app-github-status />
    </div>
    }
  `,
  styles: [`
    .access-card { margin-top:16px; padding:16px 18px; border:1px solid #d8dee9; background:var(--color-base-100); }
    .access-card-heading { display:flex; align-items:center; gap:12px; }
    .access-card-heading h2 { margin:0; font-size:17px; }
    .access-roles-heading { margin:14px 0 8px; font-size:13px; }
    .access-role-list { display:flex; flex-wrap:wrap; gap:8px; }
    .access-role { text-transform:none; }
    .health-panel { margin-top:20px; padding:16px 18px; border:1px solid #d8dee9; background:var(--color-base-100); }
    .health-heading { display:flex; align-items:center; justify-content:space-between; gap:12px; }
    .health-heading h2 { margin:0; font-size:17px; }
    .health-panel p { margin:10px 0; }
    .health-panel dl { margin:0; }
    .health-panel dl div { display:flex; gap:16px; justify-content:space-between; padding:4px 0; }
    .health-panel dt { font-weight:600; text-transform:capitalize; }
    .health-panel dd { margin:0; text-transform:capitalize; }
  `]
})
export class HomePageComponent implements OnInit {
  protected readonly scoutsMode = signal(false);
  protected readonly state = signal<LoadState>('loading');
  protected readonly services = signal<HomeService[]>([]);
  protected readonly identity = signal<UserIdentity | null>(null);
  protected readonly errorMessage = signal('');
  protected readonly sessionExpired = signal(false);
  protected readonly health = signal<HealthResponse | null>(null);
  protected readonly healthState = signal<'idle' | 'loading' | 'error' | 'data'>('idle');
  protected readonly healthComponents = computed(() =>
    Object.entries(this.health()?.services ?? {}).map(([name, status]) => ({ name, status })));
  protected readonly roles = computed(() => {
    const user = this.identity();
    if (!user) return [];
    if (user.roles?.length) return [...new Set(user.roles)];
    return user.hasScoutsRole ? [user.role, 'scouts'] : [user.role];
  });
  private readonly destroyRef = inject(DestroyRef);

  ngOnInit(): void {
    void this.load();
  }

  constructor() {
    inject(ActivatedRoute).queryParamMap.pipe(takeUntilDestroyed()).subscribe((params) => {
      const scoutsMode = params.get('service') === '1stmarown-scouts';
      this.scoutsMode.set(scoutsMode);
      if (!scoutsMode && this.healthState() === 'idle') void this.loadHealth();
    });
  }

  protected async loadHealth(): Promise<void> {
    if (this.healthState() === 'loading') return;
    this.healthState.set('loading');
    try {
      const result = await api.getHealth();
      if (this.destroyRef.destroyed) return;
      this.health.set(result);
      this.healthState.set('data');
    } catch {
      if (this.destroyRef.destroyed) return;
      this.health.set(null);
      this.healthState.set('error');
    }
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    this.errorMessage.set('');
    this.sessionExpired.set(false);
    try {
      const response = await api.getHome();
      this.services.set(response?.services ?? []);
      this.identity.set(response?.user ?? null);
      this.state.set(response && response.services.length > 0 ? 'data' : 'empty');
    } catch (error) {
      if (error instanceof ApiRequestError && error.status === 401) {
        this.services.set([]);
        this.identity.set(null);
        this.sessionExpired.set(true);
        this.state.set('empty');
        return;
      }
      this.errorMessage.set(error instanceof Error ? error.message : 'Please try again in a moment.');
      this.state.set('error');
    }
  }
}
