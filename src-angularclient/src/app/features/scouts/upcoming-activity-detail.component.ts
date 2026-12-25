import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { LucideExternalLink } from '@lucide/angular';
import qrcode from 'qrcode-generator';
import { api } from '../../core/api';
import type { UpcomingScoutsActivityDetail, UpcomingScoutsKitItem } from '../../core/api-contract';
import { ApiRequestError } from '../../core/live-api';
import { ScoutsActivityCardComponent } from './scouts-activity-card.component';

@Component({
  selector: 'app-upcoming-activity-detail',
  imports: [RouterLink, ScoutsActivityCardComponent, LucideExternalLink],
  template: `
    <div class="detail-page">
      <header class="detail-heading">
        <a class="back-link" [routerLink]="['/']" [queryParams]="{ service: '1stmarown-scouts' }">← Back to programme</a>
        <a class="btn btn-primary btn-sm" href="https://www.onlinescoutmanager.co.uk/" target="_blank" rel="noreferrer">
          Parent Portal <svg lucideExternalLink [size]="15" aria-hidden="true"></svg>
        </a>
      </header>
      @if (state() === 'loading') {
        <div class="detail-loading" role="status"><span class="loading loading-spinner loading-md"></span> Loading activity…</div>
      } @else if (state() === 'error') {
        <div class="detail-error alert alert-error" role="alert">
          <div><strong>Activity unavailable</strong><p>{{ error() }}</p></div>
          <button class="btn btn-sm" type="button" [disabled]="retryBlocked()" (click)="load()">Try again</button>
        </div>
      } @else if (activity(); as item) {
        <div class="detail-grid">
          <div class="detail-main">
            <app-scouts-activity-card [activity]="item.activity" [detail]="true" [description]="item.description" />
            @if (item.kitList; as kit) {
              <section class="kit-card" aria-labelledby="kit-heading">
                <h2 id="kit-heading">Kit list</h2>
                <p class="kit-name">{{ kit.name }}</p>
                @if (kit.instructions) { <p class="kit-instructions">{{ kit.instructions }}</p> }
                @for (group of kitGroups(); track group.heading) {
                  <h3>{{ group.heading }}</h3>
                  <ul>
                    @for (entry of group.items; track $index) {
                      <li><span>{{ entry.name }}@if (entry.quantity > 1) { ({{ entry.quantity }}) }</span>
                        @if (entry.description) { <span class="kit-description">{{ entry.description }}</span> }
                      </li>
                    }
                  </ul>
                } @empty {
                  <p>No items listed.</p>
                }
              </section>
            } @else if (item.kitListUnavailable) {
              <section class="kit-card" role="status" aria-labelledby="kit-unavailable-heading">
                <h2 id="kit-unavailable-heading">Kit list</h2>
                <p>Kit list information is unavailable. Please use Parent Portal.</p>
              </section>
            }
          </div>
          <aside class="share-card" aria-labelledby="share-heading">
            <h2 id="share-heading">Share</h2>
            <p>You can share this link with anyone. Anyone with the link can view this activity.</p>
            <label for="activity-share-link">Activity link</label>
            <div class="share-link">
              <input #shareLink id="activity-share-link" type="text" readonly [value]="shareUrl()" (focus)="shareLink.select()">
              <button class="btn btn-primary btn-sm" type="button" (click)="copyLink()">Copy</button>
            </div>
            @if (copyState() === 'copied') {
              <p class="share-feedback" role="status">Link copied.</p>
            } @else if (copyState() === 'error') {
              <p class="share-feedback" role="alert">Could not copy the link. Select it and copy it manually.</p>
            }
            @if (isLocalHost) {
              <p class="share-feedback">A localhost link only works on this device. Share from the deployed site for others to access.</p>
            }
            @if (qrCode(); as qr) {
              <div class="share-qr">
                <svg role="img" aria-label="QR code for the activity link" [attr.viewBox]="'0 0 ' + qr.size + ' ' + qr.size" shape-rendering="crispEdges">
                  <rect [attr.width]="qr.size" [attr.height]="qr.size" fill="#fff"></rect>
                  <path [attr.d]="qr.path" fill="#000"></path>
                </svg>
                <p>Open your phone's camera, point it at the QR code, then tap the link.</p>
              </div>
            } @else {
              <p class="share-feedback" role="alert">The QR code could not be generated. Use the activity link instead.</p>
            }
          </aside>
        </div>
      }
    </div>
  `,
  styles: [`
    .detail-page { max-width:1320px; margin:0 auto; }
    .detail-heading { display:flex; flex-wrap:wrap; justify-content:space-between; align-items:center; gap:12px; margin-bottom:18px; }
    .back-link { color:var(--workspace-accent-text); text-decoration:underline; }
    .detail-grid { display:grid; grid-template-columns:minmax(0,70fr) minmax(0,30fr); gap:16px; align-items:start; }
    .detail-main { display:flex; flex-direction:column; gap:16px; min-width:0; }
    .share-card,.kit-card { border:1px solid #d8dee9; border-radius:10px; background:#fff; color:#172033; padding:16px; }
    .share-card h2,.kit-card h2 { margin:0; font-size:17px; }
    .share-card p { margin:10px 0; font-size:13px; line-height:1.45; }
    .share-card label { display:block; font-size:12px; font-weight:700; margin-bottom:5px; }
    .share-link { display:flex; gap:6px; min-width:0; }
    .share-link input { min-width:0; width:100%; border:1px solid #cbd5e1; border-radius:6px; padding:6px 8px; background:#f8fafc; color:#172033; font-size:12px; }
    .share-link button { flex-shrink:0; }
    .share-card .share-feedback { font-size:12px; }
    .share-qr { display:flex; flex-wrap:wrap; gap:12px; align-items:center; margin-top:16px; }
    .share-qr svg { display:block; width:128px; height:128px; flex:none; }
    .share-qr p { flex:1 1 100px; margin:0; }
    .kit-name { margin:6px 0 0; font-weight:700; }
    .kit-instructions,.kit-description { white-space:pre-wrap; overflow-wrap:anywhere; }
    .kit-instructions { margin:10px 0 0; }
    .kit-card h3 { margin:14px 0 4px; font-size:14px; }
    .kit-card ul { margin:0; padding-left:20px; }
    .kit-card li { margin:4px 0; }
    .kit-description { display:block; color:#586477; font-size:13px; }
    .detail-loading,.detail-error { min-height:72px; display:flex; align-items:center; gap:10px; }
    .detail-error p { margin:3px 0 0; }
    @media(max-width:760px){ .detail-grid { grid-template-columns:1fr; } }
  `]
})
export class UpcomingActivityDetailComponent implements OnInit {
  protected readonly activity = signal<UpcomingScoutsActivityDetail | null>(null);
  protected readonly shareUrl = computed(() => {
    const item = this.activity()?.activity;
    if (!item) return '';
    const path = this.router.serializeUrl(this.router.createUrlTree(
      ['/scouts/upcoming', item.type, item.id], { queryParams: { service: '1stmarown-scouts' } }));
    return new URL(path, window.location.origin).href;
  });
  protected readonly qrCode = computed(() => {
    const url = this.shareUrl();
    if (!url) return null;
    try {
      const code = qrcode(0, 'M');
      code.addData(url, 'Byte');
      code.make();
      const count = code.getModuleCount();
      const parts: string[] = [];
      for (let row = 0; row < count; row++) {
        for (let column = 0; column < count; column++) {
          if (code.isDark(row, column)) parts.push(`M${column + 4} ${row + 4}h1v1h-1z`);
        }
      }
      return { size: count + 8, path: parts.join('') };
    } catch {
      return null;
    }
  });
  protected readonly copyState = signal<'idle' | 'copied' | 'error'>('idle');
  protected readonly isLocalHost = ['localhost', '127.0.0.1', '[::1]'].includes(window.location.hostname);
  protected readonly kitGroups = computed(() => {
    const groups = new Map<string, UpcomingScoutsKitItem[]>();
    for (const item of this.activity()?.kitList?.items ?? []) {
      const group = groups.get(item.heading) ?? [];
      group.push(item);
      groups.set(item.heading, group);
    }
    return Array.from(groups, ([heading, items]) => ({ heading, items }));
  });
  protected readonly state = signal<'loading' | 'error' | 'data'>('loading');
  protected readonly error = signal('');
  protected readonly retryBlocked = signal(false);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private type: 'meeting' | 'event' | null = null;
  private id = '';
  private requestId = 0;
  private retryTimer: ReturnType<typeof setTimeout> | undefined;

  ngOnInit(): void {
    this.destroyRef.onDestroy(() => clearTimeout(this.retryTimer));
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.copyState.set('idle');
      const type = params.get('type');
      this.type = type === 'meeting' || type === 'event' ? type : null;
      this.id = params.get('id') ?? '';
      void this.load();
    });
  }

  protected async copyLink(): Promise<void> {
    const url = this.shareUrl();
    this.copyState.set('idle');
    try {
      if (!navigator.clipboard?.writeText) throw new Error('Clipboard unavailable.');
      await navigator.clipboard.writeText(url);
      if (!this.destroyRef.destroyed && this.shareUrl() === url) this.copyState.set('copied');
    } catch {
      if (!this.destroyRef.destroyed && this.shareUrl() === url) this.copyState.set('error');
    }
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
