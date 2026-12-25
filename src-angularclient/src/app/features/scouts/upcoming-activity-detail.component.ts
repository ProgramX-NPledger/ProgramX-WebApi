import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { api } from '../../core/api';
import type { UpcomingScoutsActivityDetail } from '../../core/api-contract';
import { ApiRequestError } from '../../core/live-api';
import { ScoutsActivityCardComponent } from './scouts-activity-card.component';

@Component({
  selector: 'app-upcoming-activity-detail',
  imports: [RouterLink, ScoutsActivityCardComponent],
  template: `
    <div class="detail-page">
      <a class="back-link" [routerLink]="['/']" [queryParams]="{ service: '1stmarown-scouts' }">← Back to programme</a>
      @if (state() === 'loading') {
        <div class="detail-loading" role="status"><span class="loading loading-spinner loading-md"></span> Loading activity…</div>
      } @else if (state() === 'error') {
        <div class="detail-error alert alert-error" role="alert">
          <div><strong>Activity unavailable</strong><p>{{ error() }}</p></div>
          <button class="btn btn-sm" type="button" [disabled]="retryBlocked()" (click)="load()">Try again</button>
        </div>
      } @else if (activity(); as item) {
        <div class="detail-grid">
          <app-scouts-activity-card [activity]="item.activity" [detail]="true" [description]="item.description" />
          <aside class="share-card" aria-labelledby="share-heading"><h2 id="share-heading">Share</h2></aside>
        </div>
      }
    </div>
  `,
  styles: [`
    .detail-page { max-width:1320px; margin:0 auto; }
    .back-link { display:inline-block; color:var(--workspace-accent-text); text-decoration:underline; margin-bottom:18px; }
    .detail-grid { display:grid; grid-template-columns:minmax(0,70fr) minmax(0,30fr); gap:16px; align-items:start; }
    .share-card { border:1px solid #d8dee9; border-radius:10px; background:#fff; color:#172033; padding:16px; }
    .share-card h2 { margin:0; font-size:17px; }
    .detail-loading,.detail-error { min-height:72px; display:flex; align-items:center; gap:10px; }
    .detail-error p { margin:3px 0 0; }
    @media(max-width:760px){ .detail-grid { grid-template-columns:1fr; } }
  `]
})
export class UpcomingActivityDetailComponent implements OnInit {
  protected readonly activity = signal<UpcomingScoutsActivityDetail | null>(null);
  protected readonly state = signal<'loading' | 'error' | 'data'>('loading');
  protected readonly error = signal('');
  protected readonly retryBlocked = signal(false);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private type: 'meeting' | 'event' | null = null;
  private id = '';
  private requestId = 0;
  private retryTimer: ReturnType<typeof setTimeout> | undefined;

  ngOnInit(): void {
    this.destroyRef.onDestroy(() => clearTimeout(this.retryTimer));
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const type = params.get('type');
      this.type = type === 'meeting' || type === 'event' ? type : null;
      this.id = params.get('id') ?? '';
      void this.load();
    });
  }

  protected async load(): Promise<void> {
    clearTimeout(this.retryTimer);
    this.retryBlocked.set(false);
    const requestId = ++this.requestId;
    this.state.set('loading');
    this.activity.set(null);
    if (!this.type || !/^\d{1,20}$/.test(this.id)) {
      this.error.set('The activity link is invalid.');
      this.state.set('error');
      return;
    }
    try {
      const result = await api.getUpcomingScoutsActivity(this.type, this.id);
      if (requestId !== this.requestId || this.destroyRef.destroyed) return;
      this.activity.set(result);
      this.state.set('data');
    } catch (error) {
      if (requestId !== this.requestId || this.destroyRef.destroyed) return;
      if (error instanceof ApiRequestError && error.status === 429) {
        this.error.set(error.retryAfter ? `Rate limit reached. Try again after ${error.retryAfter}.` : 'The service is busy. Please try again later.');
        if (error.retryAfter) {
          const value = error.retryAfter.trim();
          const until = /^\d+$/.test(value) ? Date.now() + Number(value) * 1000 : Date.parse(value);
          if (Number.isFinite(until) && until > Date.now()) this.blockRetryUntil(until);
        }
      } else {
        this.error.set(error instanceof Error ? error.message : 'The activity could not be loaded.');
      }
      this.state.set('error');
    }
  }

  private blockRetryUntil(until: number): void {
    const remaining = until - Date.now();
    if (remaining <= 0) {
      this.retryBlocked.set(false);
      return;
    }
    this.retryBlocked.set(true);
    this.retryTimer = setTimeout(() => this.blockRetryUntil(until), Math.min(remaining, 2_147_483_647));
  }
}
