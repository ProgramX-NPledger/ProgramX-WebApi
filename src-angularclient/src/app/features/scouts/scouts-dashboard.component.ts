import { Component, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  LucideExternalLink
} from '@lucide/angular';
import { api } from '../../core/api';
import type { UpcomingScoutsActivity, ScoutsRssPost, ScoutsSectionFile } from '../../core/api-contract';
import { ApiRequestError } from '../../core/live-api';

type LoadState = 'loading' | 'error' | 'empty' | 'data';

@Component({
  selector: 'app-scouts-dashboard',
  imports: [RouterLink, LucideExternalLink],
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
            <div class="scouts-result"><strong>No upcoming activities</strong><p>There are no meetings or events to show right now.</p></div>
          } @else {
            <div class="activity-list">
              @for (activity of activities(); track activity.type + ':' + activity.id) {
                <article class="activity-card">
                  <div class="activity-type" [class.event]="activity.type === 'event'">{{ activity.type }}</div>
                  <div class="activity-body">
                    <div class="activity-date-column">
                      <time class="activity-date" [attr.datetime]="activity.date" [attr.aria-label]="formattedDate(activity.date)">
                        <span class="activity-weekday">{{ weekday(activity.date) }}</span>
                        <strong>{{ day(activity.date) }}</strong>
                        <span class="activity-month">{{ month(activity.date) }}</span>
                      </time>
                      @if (activity.type === 'event' && activity.durationDays !== null && activity.durationDays > 1) {
                        <span class="activity-duration">{{ activity.durationDays }} days</span>
                      }
                    </div>
                    <div class="activity-copy">
                      <h3>{{ activity.title }}</h3>
                      <p>{{ formattedTime(activity.startTime, activity.endTime) }}</p>
                      @if (activity.badges?.length) {
                        <div class="activity-badges" role="group" aria-label="Linked badges">
                          @for (badge of activity.badges; track $index) {
                            <img [src]="badge.imageUrl" [alt]="badge.name" [title]="badge.name" width="30" height="30" loading="lazy" referrerpolicy="no-referrer">
                          }
                        </div>
                      }
                      <div class="activity-tags" aria-label="Example tags">
                        <span>Example tag</span><span>Example tag</span>
                      </div>
                    </div>
                    <a class="activity-details" [routerLink]="['/scouts/upcoming', activity.type, activity.id]">More details <span aria-hidden="true">→</span></a>
                  </div>
                  @if (activity.needsHelpers === true) { <div class="activity-help">WE NEED YOUR HELP</div> }
                </article>
              }
            </div>
          }
        </section>

        <aside class="scouts-rss" aria-labelledby="rss-heading">
          <div class="scouts-section-heading"><h2 id="rss-heading">Recent posts</h2></div>
          @if (rssUnavailableSources().length > 0) {
            <p class="rss-warning" role="status">Some sources are unavailable: {{ rssUnavailableSources().join(', ') }}.</p>
          }
          @if (rssState() === 'loading') {
            <div class="scouts-loading" role="status" aria-label="Loading RSS posts"><span class="loading loading-spinner loading-sm"></span><span>Loading posts…</span></div>
          } @else if (rssState() === 'error') {
            <div class="scouts-result alert alert-warning" role="alert"><strong>Posts unavailable</strong><p>{{ rssError() }}</p></div>
          } @else if (rssPosts().length === 0) {
            <div class="scouts-result"><strong>No recent posts</strong></div>
          } @else {
            @for (post of rssPosts(); track post.source + post.title + post.published) {
              <article class="rss-post">
                <span class="rss-source" [class.bbc]="post.source === 'BBC News'"
                      [class.overseas]="post.source === 'British Scouting Overseas'"
                      [class.yt]="post.source === 'Scouts UK YouTube'">{{ post.source }}</span>
                <h3><a [href]="post.url" target="_blank" rel="noopener noreferrer">{{ post.title }}</a></h3>
                <time [attr.datetime]="post.published">{{ post.dateKind === 'event' ? 'Event: ' : '' }}{{ formattedPostDate(post.published, post.dateKind) }}</time>
              </article>
            }
          }
        </aside>

        <aside class="scouts-files" aria-labelledby="files-heading">
          <div class="scouts-section-heading"><h2 id="files-heading">Files</h2></div>
          @if (filesState() === 'loading') {
            <div class="scouts-loading" role="status"><span class="loading loading-spinner loading-sm"></span><span>Loading files…</span></div>
          } @else if (filesState() === 'error') {
            <div class="scouts-result alert alert-warning" role="alert">
              <strong>Files unavailable</strong><p>Open Parent Portal to view files.</p>
              <button class="btn btn-sm" type="button" (click)="loadFiles()">Try again</button>
            </div>
          } @else if (files().length === 0) {
            <div class="scouts-result"><strong>No files available</strong></div>
          } @else {
            @if (fileError()) { <p class="rss-warning" role="alert">{{ fileError() }}</p> }
            @for (file of files(); track file.id) {
              <button class="file-row" type="button" [disabled]="downloadingFile() !== null" (click)="downloadFile(file)">
                <span aria-hidden="true">{{ fileExtension(file.name) }}</span>
                <span><strong>{{ file.name }}</strong><small>{{ fileSize(file.sizeBytes) }}</small></span>
                <span aria-hidden="true">↓</span>
              </button>
            }
          }
        </aside>
      </div>
      <footer class="scouts-footer" aria-label="Scouts dashboard information">
        <p>Displayed events are not Member-specific and may not be available to book. Please use <a href="https://www.onlinescoutmanager.co.uk/" target="_blank" rel="noreferrer">Parent Portal</a> for more accurate and detailed information.</p>
        <p>No personal data is stored for provision of this data. Use <a href="https://www.onlinescoutmanager.co.uk/" target="_blank" rel="noreferrer">Parent Portal</a> for an experience specifically for a Member.</p>
      </footer>
    </div>
  `,
  styles: [`
    .scouts-page { max-width: 1320px; margin: 0 auto; }
    .scouts-heading { display:flex; justify-content:space-between; align-items:center; margin-bottom:18px; }
    .scouts-heading h1 { margin:2px 0 0; font-size:30px; letter-spacing:-.03em; }
    .scouts-kicker { margin:0; color:var(--workspace-accent-text); font-weight:800; text-transform:uppercase; letter-spacing:.08em; font-size:11px; }
    .scouts-grid { display:grid; grid-template-columns:minmax(0,70fr) 20fr 10fr; gap:16px; align-items:start; }
    .scouts-footer { margin-top:24px; padding-top:14px; border-top:1px solid #d8dee9; color:var(--workspace-muted); font-size:13px; line-height:1.5; }
    .scouts-footer p { margin:0 0 8px; }.scouts-footer a { color:inherit; text-decoration:underline; }
    .scouts-section-heading h2 { font-size:17px; margin:0 0 10px; }
    .activity-list { display:flex; flex-direction:column; gap:10px; }
    .activity-card { overflow:hidden; border:1px solid #d8dee9; border-radius:10px; background:#fff; color:#172033; }
    .activity-type { background:#137867; color:#fff; padding:6px 14px; font-size:11px; font-weight:800; letter-spacing:.08em; text-transform:uppercase; }
    .activity-type.event { background:#315ca8; }
    .activity-body { display:grid; grid-template-columns:70px minmax(0,1fr); gap:14px; padding:14px; background:linear-gradient(0deg,rgba(255,255,255,.86),rgba(255,255,255,.86)),url("https://oymcdn.co.uk/ext/mymember/dashboard/images/agm.jpg") center 80% / cover no-repeat; }
    .activity-date-column { align-self:start; }
    .activity-date { align-self:start; overflow:hidden; display:flex; flex-direction:column; align-items:center; border:1px solid #cbd5e1; border-radius:7px; background:#fff; text-align:center; }
    .activity-weekday { padding-top:5px; font-size:11px; font-weight:800; }
    .activity-date strong { font-size:27px; line-height:1.3; }
    .activity-month { align-self:stretch; background:#404a59; color:#fff; font-size:11px; font-weight:800; padding:4px; text-transform:uppercase; }
    .activity-duration { display:block; margin-top:5px; text-align:center; color:#475569; font-size:12px; font-weight:700; }
    .activity-copy h3 { margin:0 0 4px; font-size:18px; }.activity-copy p { margin:0; color:#586477; font-size:13px; }
    .activity-badges { display:flex; flex-wrap:wrap; gap:4px; margin-top:10px; }.activity-badges img { width:30px; height:30px; object-fit:contain; }
    .activity-tags { display:flex; flex-wrap:wrap; gap:6px; margin-top:10px; }.activity-tags span { border:1px solid #cbd5e1; border-radius:999px; padding:3px 8px; color:#475569; font-size:11px; }
    .activity-details { grid-column:2; justify-self:end; color:#315ca8; font-size:13px; font-weight:700; text-decoration:underline; }
    .activity-help { padding:8px 14px; background:#b45309; color:#fff; font-size:12px; font-weight:800; letter-spacing:.04em; }
    .scouts-rss,.scouts-files { min-width:0; }.rss-post { padding:10px 0; border-bottom:1px solid #d8dee9; }.rss-source { display:inline-block; border-radius:999px; padding:3px 8px; background:#5b21b6; color:#fff; font-size:10px; font-weight:700; }.rss-source.bbc { background:#b91c1c; }.rss-source.overseas { background:#166534; }.rss-source.yt { background:#1d4ed8; }.rss-post h3 { margin:4px 0; font-size:13px; overflow-wrap:anywhere; }.rss-post a { color:inherit; text-decoration:underline; }.rss-post time,.rss-warning { color:var(--workspace-muted); font-size:11px; }.rss-warning { overflow-wrap:anywhere; }
    .file-row { width:100%; display:grid; grid-template-columns:25px minmax(0,1fr) 15px; align-items:center; gap:7px; text-align:left; border:1px solid #d8dee9; border-radius:8px; background:white; color:#172033; padding:8px; margin-bottom:7px; }.file-row strong,.file-row small { display:block; }.file-row strong { font-size:11px; overflow-wrap:anywhere; }.file-row small { color:#667085; font-size:9px; }
    .scouts-loading,.scouts-result { min-height:72px; display:flex; align-items:center; justify-content:center; gap:8px; border:1px solid #d8dee9; border-radius:10px; background:white; color:#172033; padding:12px; }.scouts-result { flex-direction:column; }.scouts-result p { margin:3px 0 0; color:#667085; font-size:12px; }
    @media(max-width:1100px){ .scouts-grid{grid-template-columns:minmax(0,70fr) 30fr;} .scouts-files{grid-column:1/-1;} }
    @media(max-width:760px){ .scouts-grid{grid-template-columns:1fr;} .activity-body{grid-template-columns:60px minmax(0,1fr);} }
  `]
})
export class ScoutsDashboardComponent implements OnInit {
  protected readonly activities = signal<UpcomingScoutsActivity[]>([]);
  protected readonly rssPosts = signal<ScoutsRssPost[]>([]);
  protected readonly files = signal<ScoutsSectionFile[]>([]);
  protected readonly filesState = signal<LoadState>('loading');
  protected readonly fileError = signal('');
  protected readonly downloadingFile = signal<string | null>(null);
  protected readonly rssUnavailableSources = signal<string[]>([]);
  protected readonly activitiesState = signal<LoadState>('loading');
  protected readonly rssState = signal<LoadState>('loading');
  protected readonly activitiesError = signal('');
  protected readonly activitiesErrorTitle = signal('Activities unavailable');
  protected readonly rssError = signal('');

  ngOnInit(): void {
    void this.loadActivities();
    void this.loadRss();
    void this.loadFiles();
  }

  protected async loadFiles(): Promise<void> {
    this.filesState.set('loading');
    this.fileError.set('');
    try {
      const files = await api.listScoutsFiles();
      this.files.set(files);
      this.filesState.set(files.length ? 'data' : 'empty');
    } catch {
      this.filesState.set('error');
    }
  }

  protected async downloadFile(file: ScoutsSectionFile): Promise<void> {
    this.fileError.set('');
    this.downloadingFile.set(file.id);
    try {
      const blob = await api.getScoutsFile(file.id);
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = file.name;
      link.click();
      URL.revokeObjectURL(url);
    } catch {
      this.fileError.set('The file could not be downloaded. Please try again or use Parent Portal.');
    } finally {
      this.downloadingFile.set(null);
    }
  }

  protected fileExtension(name: string): string {
    const extension = name.includes('.') ? name.split('.').pop() : '';
    return extension ? extension.slice(0, 4).toUpperCase() : 'FILE';
  }

  protected fileSize(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(0)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  }

  protected async loadActivities(): Promise<void> {
    this.activitiesState.set('loading');
    this.activitiesError.set('');
    try {
      const activities = await api.listUpcomingScoutsActivities();
      this.activities.set(activities);
      this.activitiesState.set(activities.length === 0 ? 'empty' : 'data');
    } catch (error) {
      this.setRateLimitError(error);
      this.activitiesState.set('error');
    }
  }

  protected async loadRss(): Promise<void> {
    this.rssState.set('loading');
    this.rssUnavailableSources.set([]);
    try {
      const result = await api.listScoutsRss();
      this.rssPosts.set(result.items);
      this.rssUnavailableSources.set(result.unavailableSources);
      this.rssState.set(this.rssPosts().length === 0 ? 'empty' : 'data');
    } catch (error) {
      this.rssError.set(error instanceof Error ? error.message : 'Posts could not be loaded.');
      this.rssState.set('error');
    }
  }

  protected day(value: string): string { return new Intl.DateTimeFormat('en-GB', { day: '2-digit', timeZone: 'UTC' }).format(new Date(value)); }
  protected weekday(value: string): string { return ['SUN', 'MON', 'TUES', 'WED', 'THUR', 'FRI', 'SAT'][new Date(value).getUTCDay()]; }
  protected month(value: string): string { return new Intl.DateTimeFormat('en-GB', { month: 'short', timeZone: 'UTC' }).format(new Date(value)); }
  protected formattedDate(value: string): string { return new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeZone: 'UTC' }).format(new Date(value)); }
  protected formattedTime(start: string | null, end: string | null): string {
    return start ? (end ? `${start} – ${end}` : start) : 'Time to be confirmed';
  }
  protected formattedPostDate(value: string, kind: ScoutsRssPost['dateKind']): string {
    return new Intl.DateTimeFormat('en-GB', kind === 'event'
      ? { dateStyle: 'medium', timeZone: 'UTC' }
      : { dateStyle: 'medium', timeStyle: 'short', timeZone: 'UTC' }).format(new Date(value));
  }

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
