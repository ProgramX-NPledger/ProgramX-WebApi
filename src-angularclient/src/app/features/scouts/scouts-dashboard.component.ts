import { Component, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  LucideDownload,
  LucideExternalLink,
  LucideFileText
} from '@lucide/angular';
import { api } from '../../core/api';
import type { ScoutsActivity, ScoutsRssPost } from '../../core/api-contract';
import { ApiRequestError } from '../../core/live-api';

type LoadState = 'loading' | 'error' | 'empty' | 'data';

@Component({
  selector: 'app-scouts-dashboard',
  imports: [RouterLink, LucideDownload, LucideExternalLink, LucideFileText],
  template: `
    <div class="scouts-page">
      <header class="scouts-heading">
        <div>
          <p class="scouts-kicker">1st Marown Scouts</p>
          <h1>Programme dashboard</h1>
        </div>
        <a class="btn btn-primary btn-sm" href="https://www.onlinescoutmanager.co.uk/" target="_blank" rel="noreferrer">
          Parent Portal <svg lucideExternalLink [size]="15" aria-hidden="true"></svg>
        </a>
      </header>

      <section class="scouts-banner" aria-label="Scouts programme notice">
        <span class="scouts-banner-dot"></span>
        <div>
          <strong>Programme notice</strong>
          <p>Approved meetings and events are shown here. Personal and sensitive details remain in Parent Portal.</p>
        </div>
      </section>

      <div class="scouts-grid">
        <section aria-labelledby="activities-heading">
          <div class="scouts-section-heading"><h2 id="activities-heading">Activities</h2></div>
          @if (activitiesState() === 'loading') {
            <div class="scouts-loading" role="status" aria-label="Loading activities"><span class="loading loading-spinner loading-md"></span><span>Loading activities…</span></div>
          } @else if (activitiesState() === 'error') {
            <div class="scouts-result alert alert-error" role="alert">
              <div><strong>{{ activitiesErrorTitle() }}</strong><p>{{ activitiesError() }}</p></div>
              @if (activitiesState() !== 'loading') { <button class="btn btn-sm" type="button" (click)="loadActivities()">Try again</button> }
            </div>
          } @else if (activities().length === 0) {
            <div class="scouts-result"><strong>No approved activities</strong><p>There are no meetings or events to show right now.</p></div>
          } @else {
            <div class="activity-list">
              @for (activity of activities(); track activity.id) {
                <article class="activity-card" [class.event-card]="activity.type === 'event'">
                  <div class="activity-date">
                    <strong>{{ day(activity.start) }}</strong>
                    <span>{{ month(activity.start) }}</span>
                  </div>
                  <div class="activity-copy">
                    <span class="activity-badge" [class.event]="activity.type === 'event'">{{ activity.status }}</span>
                    <h3>{{ activity.title }}</h3>
                    <p>{{ formattedDate(activity.start) }} · {{ activity.location }}</p>
                  </div>
                  <a class="btn btn-ghost btn-sm" [routerLink]="['/scouts/activities', activity.type, activity.id]" [queryParams]="{ service: '1stmarown-scouts' }">
                    Open <svg lucideExternalLink [size]="14" aria-hidden="true"></svg>
                  </a>
                </article>
              }
            </div>
          }
        </section>

        <aside class="scouts-rss" aria-labelledby="rss-heading">
          <div class="scouts-section-heading"><h2 id="rss-heading">Recent posts</h2></div>
          @if (rssState() === 'loading') {
            <div class="scouts-loading" role="status" aria-label="Loading RSS posts"><span class="loading loading-spinner loading-sm"></span><span>Loading posts…</span></div>
          } @else if (rssState() === 'error') {
            <div class="scouts-result alert alert-warning" role="alert"><strong>Posts unavailable</strong><p>{{ rssError() }}</p></div>
          } @else if (rssPosts().length === 0) {
            <div class="scouts-result"><strong>No recent posts</strong></div>
          } @else {
            @for (post of rssPosts(); track post.title) {
              <article class="rss-post">
                <span>{{ post.source }}</span>
                <h3>{{ post.title }}</h3>
                <time [attr.datetime]="post.published">{{ formattedPostDate(post.published) }}</time>
              </article>
            }
          }
        </aside>

        <aside class="scouts-files" aria-labelledby="files-heading">
          <div class="scouts-section-heading"><h2 id="files-heading">Files</h2></div>
          @if (filesState() === 'loading') {
            <div class="scouts-loading" role="status" aria-label="Loading files"><span class="loading loading-spinner loading-sm"></span><span>Loading files…</span></div>
          } @else if (filesState() === 'error') {
            <div class="scouts-result alert alert-warning" role="alert"><strong>Files unavailable</strong><p>Files could not be loaded. Try again using the activities retry button.</p></div>
          } @else if (files().length === 0) {
            <div class="scouts-result"><strong>No approved files</strong></div>
          } @else {
            @for (file of files(); track file.id) {
              <button class="file-row" type="button" (click)="download(file.activityType, file.activityId, file.id, file.name)">
                <svg lucideFileText [size]="18" aria-hidden="true"></svg>
                <span><strong>{{ file.name }}</strong><small>{{ file.type }} · {{ fileSize(file.sizeBytes) }}</small></span>
                <svg lucideDownload [size]="15" aria-hidden="true"></svg>
              </button>
            }
          }
        </aside>
      </div>
    </div>
  `,
  styles: [`
    .scouts-page { max-width: 1320px; margin: 0 auto; }
    .scouts-heading { display:flex; justify-content:space-between; align-items:center; margin-bottom:18px; }
    .scouts-heading h1 { margin:2px 0 0; font-size:30px; letter-spacing:-.03em; }
    .scouts-kicker { margin:0; color:var(--workspace-accent-text); font-weight:800; text-transform:uppercase; letter-spacing:.08em; font-size:11px; }
    .scouts-banner { display:flex; gap:12px; align-items:flex-start; border-radius:10px; background:#fff4dc; border:1px solid #f4d9a0; padding:14px 16px; color:#63491c; margin-bottom:18px; }
    .scouts-banner-dot { width:10px; height:10px; border-radius:50%; background:#e9a23b; margin-top:5px; flex:none; }
    .scouts-banner p { margin:3px 0 0; }
    .scouts-grid { display:grid; grid-template-columns:minmax(0,75fr) 20fr 5fr; gap:16px; align-items:start; }
    .scouts-section-heading h2 { font-size:17px; margin:0 0 10px; }
    .activity-list { display:flex; flex-direction:column; gap:10px; }
    .activity-card { display:grid; grid-template-columns:64px minmax(0,1fr) auto; align-items:center; gap:14px; min-height:96px; border-left:4px solid #1f9d8a; border-radius:10px; background:#e9f7f4; color:#172033; border-top:1px solid #d8dee9; border-right:1px solid #d8dee9; border-bottom:1px solid #d8dee9; padding:12px; }
    .activity-card.event-card { border-left-color:#5b7cbd; background:#edf2fb; }
    .activity-card .btn { color:inherit; }
    .activity-date { display:flex; flex-direction:column; align-items:center; border-right:1px solid #d8dee9; }
    .activity-date strong { font-size:24px; }.activity-date span { color:#586477; text-transform:uppercase; font-size:11px; }
    .activity-copy h3 { margin:4px 0 3px; }.activity-copy p { margin:0; color:#586477; font-size:12px; }
    .activity-badge { border-radius:999px; background:#137867; color:white; font-size:10px; padding:3px 7px; }.activity-badge.event { background:#4665a3; }
    .scouts-rss,.scouts-files { min-width:0; }.rss-post { padding:10px 0; border-bottom:1px solid #d8dee9; }.rss-post span { color:var(--workspace-muted); font-size:10px; }.rss-post h3 { margin:4px 0; font-size:13px; }.rss-post time { color:var(--workspace-muted); font-size:11px; }
    .file-row { width:100%; display:grid; grid-template-columns:18px minmax(0,1fr) 15px; align-items:center; gap:7px; text-align:left; border:1px solid #d8dee9; border-radius:8px; background:white; color:#172033; padding:8px; margin-bottom:7px; }.file-row strong,.file-row small { display:block; }.file-row strong { font-size:11px; }.file-row small { color:#667085; font-size:9px; }
    .scouts-loading,.scouts-result { min-height:72px; display:flex; align-items:center; justify-content:center; gap:8px; border:1px solid #d8dee9; border-radius:10px; background:white; color:#172033; padding:12px; }.scouts-result { flex-direction:column; }.scouts-result p { margin:3px 0 0; color:#667085; font-size:12px; }
    @media(max-width:1100px){ .scouts-grid{grid-template-columns:minmax(0,75fr) 25fr;} .scouts-files{grid-column:1/-1;} }
    @media(max-width:760px){ .scouts-grid{grid-template-columns:1fr;} .activity-card{grid-template-columns:54px minmax(0,1fr);} }
  `]
})
export class ScoutsDashboardComponent implements OnInit {
  protected readonly activities = signal<ScoutsActivity[]>([]);
  protected readonly rssPosts = signal<ScoutsRssPost[]>([]);
  protected readonly files = signal<(ScoutsActivity['attachments'][number] & { activityId: string; activityType: 'meeting' | 'event' })[]>([]);
  protected readonly activitiesState = signal<LoadState>('loading');
  protected readonly rssState = signal<LoadState>('loading');
  protected readonly filesState = signal<LoadState>('loading');
  protected readonly activitiesError = signal('');
  protected readonly activitiesErrorTitle = signal('Activities unavailable');
  protected readonly rssError = signal('');

  ngOnInit(): void {
    void this.loadActivities();
    void this.loadRss();
  }

  protected async loadActivities(): Promise<void> {
    this.activitiesState.set('loading');
    this.filesState.set('loading');
    this.activitiesError.set('');
    try {
      const response = await api.listScoutsActivities(undefined, undefined, 0, 100);
      this.activities.set(response.items);
      this.files.set(response.items.flatMap((activity) =>
        activity.attachments.map((attachment) => ({ ...attachment, activityId: activity.id, activityType: activity.type }))
      ));
      this.activitiesState.set(response.items.length === 0 ? 'empty' : 'data');
      this.filesState.set(this.files().length === 0 ? 'empty' : 'data');
    } catch (error) {
      this.setRateLimitError(error);
      this.activitiesState.set('error');
      this.filesState.set('error');
    }
  }

  protected async loadRss(): Promise<void> {
    this.rssState.set('loading');
    try {
      this.rssPosts.set(await api.listScoutsRss());
      this.rssState.set(this.rssPosts().length === 0 ? 'empty' : 'data');
    } catch (error) {
      this.rssError.set(error instanceof Error ? error.message : 'Posts could not be loaded.');
      this.rssState.set('error');
    }
  }

  protected async download(type: 'meeting' | 'event', activityId: string, attachmentId: string, name: string): Promise<void> {
    try {
      const blob = await api.getScoutsAttachment(type, activityId, attachmentId);
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = `${name}.pdf`;
      link.click();
      URL.revokeObjectURL(url);
    } catch (error) {
      this.activitiesError.set(error instanceof Error ? error.message : 'The attachment could not be downloaded.');
    }
  }

  protected day(value: string): string { return new Intl.DateTimeFormat('en-GB', { day: '2-digit', timeZone: 'UTC' }).format(new Date(value)); }
  protected month(value: string): string { return new Intl.DateTimeFormat('en-GB', { month: 'short', timeZone: 'UTC' }).format(new Date(value)); }
  protected formattedDate(value: string): string { return new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'UTC' }).format(new Date(value)); }
  protected formattedPostDate(value: string): string { return new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'UTC' }).format(new Date(value)); }
  protected fileSize(bytes: number): string { return bytes >= 1024 * 1024 ? `${(bytes / 1024 / 1024).toFixed(1)} MB` : `${Math.round(bytes / 1024)} KB`; }

  private setRateLimitError(error: unknown): void {
    if (error instanceof ApiRequestError && error.status === 429) {
      this.activitiesErrorTitle.set('Rate limit reached');
      this.activitiesError.set(error.retryAfter
        ? `Try again after ${error.retryAfter}.`
        : 'The service is busy. Please try again later.');
      return;
    }
    this.activitiesError.set(error instanceof Error ? error.message : 'Activities could not be loaded.');
  }
}
