import { Component, OnDestroy, OnInit, signal } from '@angular/core';
import {
  LucideExternalLink,
  LucideLightbulb
} from '@lucide/angular';
import { api } from '../../core/api';
import type { ActivityExtra, ActivityExtraKind, UpcomingScoutsActivity, ScoutsRssPost, ScoutsSectionFile } from '../../core/api-contract';
import { ApiRequestError } from '../../core/live-api';
import { StatusIndicatorComponent } from '../../shared/status-indicator.component';
import { ScoutsActivityCardComponent, type ActivityExtraState } from './scouts-activity-card.component';
import { ScoutsLoadingComponent } from './scouts-loading.component';
import { ScoutMessagesPanelComponent } from './scout-messages-panel.component';
import { renderScoutMessage } from './scout-message-format';

type LoadState = 'loading' | 'error' | 'empty' | 'data';

const didYouKnowTips = [
  'You can use [https://scouting.programx.co.uk](https://scouting.programx.co.uk) to get here even quicker.',
  'You can always contact your Leaders and Trustees on WhatsApp or Parent Portal.',
  'If you need any help on using this, Parents Portal or Scouting, ask a Leader.',
  'Programme information is intended not to include personal information, but page visits are recorded and may contain personal data.'
];

@Component({
  selector: 'app-scouts-dashboard',
  imports: [ScoutsActivityCardComponent, ScoutsLoadingComponent, ScoutMessagesPanelComponent, LucideExternalLink, LucideLightbulb, StatusIndicatorComponent],
  template: `
    <div class="scouts-page">
      <header class="scouts-heading">
        <div>
          <p class="scouts-kicker">1st Marown Scouts</p>
          <h1>Programme dashboard</h1>
        </div>
        <a class="btn btn-primary btn-sm" href="https://www.onlinescoutmanager.co.uk/login.php" target="_blank" rel="noreferrer">
          Parent Portal <svg lucideExternalLink [size]="15" aria-hidden="true"></svg>
        </a>
      </header>

      <app-scout-messages-panel />

      <div class="scouts-grid">
        <section aria-label="Activities">
          @if (activitiesState() === 'loading') {
            <div class="scouts-loading"><app-scouts-loading label="Loading activities" /></div>
          } @else if (activitiesState() === 'empty') {
            <div class="scouts-result"><strong>No upcoming activities</strong><p>There are no meetings or events to show right now.</p></div>
          } @else if (activitiesState() === 'data') {
            <div class="activity-list">
              @for (activity of activities(); track activity.type + ':' + activity.id) {
                <app-scouts-activity-card [activity]="activity" [hasFiles]="activitiesWithFiles().has(activity.type + ':' + activity.id)"
                  [atHomeEnabled]="activitiesAtHome().has(activity.type + ':' + activity.id)"
                  [extraState]="activityExtras().get(activity.type + ':' + activity.id) ?? null"
                  (retryExtra)="retryActivityExtra(activity, $event)" />
              }
            </div>
          }
        </section>

        <aside class="scouts-rss" aria-label="Recent posts">
          @if (rssState() === 'loading') {
            <div class="scouts-loading"><app-scouts-loading size="sm" label="Loading RSS posts" /></div>
          } @else if (rssState() === 'empty') {
            <div class="scouts-result"><strong>No recent posts</strong></div>
          } @else if (rssState() === 'data') {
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

        <aside class="scouts-files" aria-label="Files">
          <section class="did-you-know" aria-labelledby="did-you-know-heading">
            <h2 id="did-you-know-heading"><svg lucideLightbulb [size]="18" aria-hidden="true"></svg> Did you know</h2>
            <div class="activity-description-markdown" [innerHTML]="didYouKnowHtml"></div>
          </section>
          @if (filesState() === 'loading') {
            <div class="scouts-loading"><app-scouts-loading size="sm" label="Loading files" /></div>
          } @else if (filesState() === 'empty') {
            <div class="scouts-result"><strong>No files available</strong></div>
          } @else if (filesState() === 'data') {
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
        <p>Displayed events are not Member-specific and may not be available to book. Please use <a href="https://www.onlinescoutmanager.co.uk/login.php" target="_blank" rel="noreferrer">Parent Portal</a> for more accurate and detailed information.</p>
        <p>No personal data is stored for provision of this data. Use <a href="https://www.onlinescoutmanager.co.uk/login.php" target="_blank" rel="noreferrer">Parent Portal</a> for an experience specifically for a Member.</p>
      </footer>
      @if (activitiesState() === 'error' ||
           rssState() === 'error' || rssUnavailableSources().length > 0 || filesState() === 'error' || fileError()) {
        <section class="scouts-errors" aria-label="Dashboard errors">
          @if (activitiesState() === 'error') {
            <div class="scouts-error">
              <span role="alert"><app-status-indicator status="failure" [label]="activitiesErrorTitle() + ': ' + activitiesError()" /></span>
              @if (activitiesErrorReference(); as reference) { <span>Reference: {{ reference }}</span> }
              <button class="btn btn-sm" type="button" (click)="loadActivities()">Try again</button>
            </div>
          }
          @if (rssState() === 'error') {
            <div class="scouts-error" role="alert"><app-status-indicator status="failure" [label]="'Posts unavailable: ' + rssError()" /></div>
          }
          @if (rssUnavailableSources().length > 0) {
            <div class="scouts-error" role="status"><app-status-indicator status="failure" [label]="'Some sources are unavailable: ' + rssUnavailableSources().join(', ') + '.'" /></div>
          }
          @if (filesState() === 'error') {
            <div class="scouts-error">
              <span role="alert"><app-status-indicator status="failure" label="Files unavailable. Open Parent Portal to view files." /></span>
              <button class="btn btn-sm" type="button" (click)="loadFiles()">Try again</button>
            </div>
          }
          @if (fileError()) {
            <div class="scouts-error" role="alert"><app-status-indicator status="failure" [label]="fileError()" /></div>
          }
        </section>
      }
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
    .activity-list { display:flex; flex-direction:column; gap:10px; }
    .scouts-rss,.scouts-files { min-width:0; }.rss-post { padding:10px 0; border-bottom:1px solid #d8dee9; }.rss-source { color:#5b21b6; font-size:10px; font-weight:700; text-transform:uppercase; }.rss-source.bbc { color:#b91c1c; }.rss-source.overseas { color:#166534; }.rss-source.yt { color:#1d4ed8; }.rss-post h3 { margin:4px 0; font-size:13px; overflow-wrap:anywhere; }.rss-post a { color:inherit; text-decoration:underline; }.rss-post time { color:var(--workspace-muted); font-size:11px; }
    .did-you-know { margin-bottom:16px; padding:12px; border:1px solid #d8dee9; border-radius:10px; background:var(--color-base-100); color:var(--color-base-content); font-size:13px; line-height:1.45; overflow-wrap:anywhere; }
    .did-you-know h2 { display:flex; align-items:center; gap:6px; margin:0 0 8px; font-size:15px; }
    .did-you-know h2 svg { flex:none; color:#b77900; }
    .scouts-errors { display:flex; flex-direction:column; gap:8px; margin-top:16px; }
    .scouts-error { display:flex; align-items:center; flex-wrap:wrap; gap:8px; overflow-wrap:anywhere; color:#b91c1c; }
    .file-row { width:100%; display:grid; grid-template-columns:25px minmax(0,1fr) 15px; align-items:center; gap:7px; text-align:left; border:1px solid #d8dee9; border-radius:8px; background:white; color:#172033; padding:8px; margin-bottom:7px; }.file-row strong,.file-row small { display:block; }.file-row strong { font-size:11px; overflow-wrap:anywhere; }.file-row small { color:#667085; font-size:9px; }
    .scouts-loading,.scouts-result { min-height:72px; display:flex; align-items:center; justify-content:center; gap:8px; border:1px solid #d8dee9; border-radius:10px; background:white; color:#172033; padding:12px; }.scouts-result { flex-direction:column; }.scouts-result p { margin:3px 0 0; color:#667085; font-size:12px; }
    @media(max-width:1100px){ .scouts-grid{grid-template-columns:minmax(0,70fr) 30fr;} .scouts-files{grid-column:1/-1;} }
    @media(max-width:760px){ .scouts-grid{grid-template-columns:1fr;} }
  `]
})
export class ScoutsDashboardComponent implements OnInit, OnDestroy {
  protected readonly didYouKnowHtml = renderScoutMessage(didYouKnowTips[Math.floor(Math.random() * didYouKnowTips.length)]);
  protected readonly activities = signal<UpcomingScoutsActivity[]>([]);
  protected readonly activitiesWithFiles = signal<Set<string>>(new Set());
  protected readonly activitiesAtHome = signal<Set<string>>(new Set());
  protected readonly activityExtras = signal<Map<string, ActivityExtraState>>(new Map());
  private loadVersion = 0;
  private batchAbort?: AbortController;
  private activeExtras = 0;
  private extraQueue: { activity: UpcomingScoutsActivity; kind: ActivityExtraKind; version: number }[] = [];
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
  protected readonly activitiesErrorReference = signal<string | undefined>(undefined);
  protected readonly rssError = signal('');

  ngOnInit(): void {
    void this.loadActivities();
    void this.loadRss();
    void this.loadFiles();
  }

  ngOnDestroy(): void {
    this.loadVersion++;
    this.batchAbort?.abort();
    this.extraQueue = [];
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
    const version = ++this.loadVersion;
    this.batchAbort?.abort();
    this.extraQueue = [];
    this.activitiesState.set('loading');
    this.activitiesError.set('');
    this.activitiesErrorTitle.set('Activities unavailable');
    this.activitiesErrorReference.set(undefined);
    try {
      const activities = await api.listUpcomingScoutsActivities();
      if (version !== this.loadVersion) return;
      this.activities.set(activities);
      this.activitiesState.set(activities.length === 0 ? 'empty' : 'data');
      this.activitiesWithFiles.set(new Set());
      this.activitiesAtHome.set(new Set());
      const states = new Map<string, ActivityExtraState>();
      for (const activity of activities) {
        const key = `${activity.type}:${activity.id}`;
        states.set(key, {
          description: { status: 'loading' }, 'at-home': { status: 'loading' }, files: { status: 'loading' },
          badges: { status: activity.type === 'event' ? 'loading' : 'loaded' }
        });
      }
      this.activityExtras.set(states);
      if (activities.length) void this.loadActivityExtrasBatch(activities, version);
    } catch (error) {
      if (version !== this.loadVersion) return;
      this.setRateLimitError(error);
      this.activitiesState.set('error');
    }
  }

  private async loadActivityExtrasBatch(activities: UpcomingScoutsActivity[], version: number): Promise<void> {
    const controller = new AbortController();
    this.batchAbort = controller;
    const pending = new Map<string, { activity: UpcomingScoutsActivity; kind: ActivityExtraKind }>();
    for (const activity of activities) {
      for (const kind of (activity.type === 'event'
        ? ['description', 'at-home', 'files', 'badges'] as const
        : ['description', 'at-home', 'files'] as const)) {
        pending.set(`${activity.type}:${activity.id}:${kind}`, { activity, kind });
      }
    }
    try {
      await api.listDashboardActivityExtras(result => {
        if (version !== this.loadVersion) return;
        const key = `${result.type}:${result.id}:${result.kind}`;
        const task = pending.get(key);
        if (!task) return;
        pending.delete(key);
        if (result.extra) this.applyActivityExtra(task.activity, task.kind, result.extra);
        else this.setExtraState(`${result.type}:${result.id}`, result.kind,
          { status: 'error', correlationId: result.correlationId ?? undefined });
      }, controller.signal);
      if (version !== this.loadVersion) return;
      for (const { activity, kind } of pending.values())
        this.setExtraState(`${activity.type}:${activity.id}`, kind, { status: 'error' });
    } catch (error) {
      if (version !== this.loadVersion) return;
      for (const { activity, kind } of pending.values())
        this.setExtraState(`${activity.type}:${activity.id}`, kind,
          { status: 'error', correlationId: error instanceof ApiRequestError ? error.correlationId : undefined });
    }
  }

  protected retryActivityExtra(activity: UpcomingScoutsActivity, kind: ActivityExtraKind): void {
    const key = `${activity.type}:${activity.id}`;
    if (this.activityExtras().get(key)?.[kind].status !== 'error') return;
    this.setExtraState(key, kind, { status: 'loading' });
    this.extraQueue.push({ activity, kind, version: this.loadVersion });
    this.drainExtraQueue();
  }

  private drainExtraQueue(): void {
    while (this.activeExtras < 3 && this.extraQueue.length) {
      const task = this.extraQueue.shift();
      if (!task || task.version !== this.loadVersion) continue;
      this.activeExtras++;
      void this.loadActivityExtra(task.activity, task.kind, task.version).finally(() => {
        this.activeExtras--;
        this.drainExtraQueue();
      });
    }
  }

  private async loadActivityExtra(activity: UpcomingScoutsActivity, kind: ActivityExtraKind, version: number): Promise<void> {
    const key = `${activity.type}:${activity.id}`;
    try {
      const extra = await api.getDashboardActivityExtra(activity.type, activity.id, kind);
      if (version !== this.loadVersion) return;
      this.applyActivityExtra(activity, kind, extra);
    } catch (error) {
      if (version !== this.loadVersion) return;
      this.setExtraState(key, kind, { status: 'error', correlationId: error instanceof ApiRequestError ? error.correlationId : undefined });
    }
  }

  private applyActivityExtra(activity: UpcomingScoutsActivity, kind: ActivityExtraKind, extra: ActivityExtra): void {
    const key = `${activity.type}:${activity.id}`;
    if (kind === 'files' && extra.hasFiles) this.activitiesWithFiles.update(values => new Set([...values, key]));
    if (kind === 'at-home' && extra.enabled) this.activitiesAtHome.update(values => new Set([...values, key]));
    if (kind === 'description' || kind === 'badges') {
      this.activities.update(values => values.map(item => item.type !== activity.type || item.id !== activity.id ? item :
        kind === 'description'
          ? { ...item, description: extra.description, startTime: item.startTime ?? extra.startTime, endTime: item.endTime ?? extra.endTime }
          : { ...item, badges: extra.badges }));
    }
    this.setExtraState(key, kind, { status: 'loaded' });
  }

  private setExtraState(key: string, kind: ActivityExtraKind, state: ActivityExtraState[ActivityExtraKind]): void {
    this.activityExtras.update(values => {
      const existing = values.get(key);
      if (!existing) return values;
      const updated = new Map(values);
      updated.set(key, { ...existing, [kind]: state });
      return updated;
    });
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

  protected formattedPostDate(value: string, kind: ScoutsRssPost['dateKind']): string {
    return new Intl.DateTimeFormat('en-GB', kind === 'event'
      ? { dateStyle: 'medium', timeZone: 'UTC' }
      : { dateStyle: 'medium', timeStyle: 'short', timeZone: 'UTC' }).format(new Date(value));
  }

  private setRateLimitError(error: unknown): void {
    this.activitiesErrorReference.set(error instanceof ApiRequestError ? error.correlationId : undefined);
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
