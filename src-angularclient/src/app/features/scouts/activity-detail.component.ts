import { Component, OnInit, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { LucideArrowLeft, LucideDownload, LucideLink, LucideRefreshCw } from '@lucide/angular';
import { api } from '../../core/api';
import type { ScoutsActivity } from '../../core/api-contract';
import { ScoutsLoadingComponent } from './scouts-loading.component';

@Component({
  selector: 'app-scouts-activity-detail',
  imports: [RouterLink, LucideArrowLeft, LucideDownload, LucideLink, LucideRefreshCw, ScoutsLoadingComponent],
  template: `
    <div class="activity-detail-page">
      <a class="btn btn-ghost btn-sm" [routerLink]="['/']" [queryParams]="{ service: '1stmarown-scouts' }">
        <svg lucideArrowLeft [size]="15" aria-hidden="true"></svg> Back to programme
      </a>
      @if (state() === 'loading') {
        <div class="activity-detail-loading"><app-scouts-loading size="lg" label="Loading activity" /></div>
      } @else if (state() === 'error') {
        <div class="alert alert-error mt-4" role="alert"><div><strong>Activity unavailable</strong><p>{{ error() }}</p></div><button class="btn btn-sm" type="button" (click)="load()"><svg lucideRefreshCw [size]="15"></svg>Try again</button></div>
      } @else if (activity(); as item) {
        <article class="activity-detail-card">
          <section class="activity-detail-main">
            <span class="activity-detail-type">{{ item.status }}</span>
            <h1>{{ item.title }}</h1>
            <dl>
              <div><dt>Date</dt><dd>{{ formattedDate(item.start) }}</dd></div>
              <div><dt>Location</dt><dd>{{ item.location }}</dd></div>
              <div><dt>Details</dt><dd>{{ item.description ?? 'Details remain in Parent Portal.' }}</dd></div>
            </dl>
          </section>
          <aside>
            <h2>Attachments</h2>
            @if (item.attachments.length === 0) {
              <p>No approved attachments.</p>
            } @else {
              @for (file of item.attachments; track file.id) {
                <button class="btn btn-outline btn-sm w-full justify-between" type="button" (click)="download(file.id, file.name)">
                  {{ file.name }} <svg lucideDownload [size]="15" aria-hidden="true"></svg>
                </button>
              }
            }
          </aside>
        </article>
        <div class="activity-action-bar">
          <button class="btn btn-primary" type="button" (click)="copyPermalink()"><svg lucideLink [size]="16" aria-hidden="true"></svg>{{ copied() ? 'Permalink copied' : 'Copy permalink' }}</button>
          <a class="btn btn-outline" href="https://www.onlinescoutmanager.co.uk/login.php" target="_blank" rel="noreferrer">Open Parent Portal</a>
        </div>
      }
    </div>
  `,
  styles: [`
    .activity-detail-page { max-width:1320px; margin:0 auto; }.activity-detail-page > a,.activity-action-bar .btn-outline { color:inherit; }.activity-detail-loading { min-height:320px; display:flex; align-items:center; justify-content:center; gap:10px; }
    .activity-detail-card { display:grid; grid-template-columns:minmax(0,2fr) minmax(260px,1fr); gap:18px; margin-top:18px; }
    .activity-detail-main,.activity-detail-card aside { border:1px solid #d8dee9; border-radius:12px; background:white; color:#172033; padding:24px; box-shadow:0 8px 22px rgb(15 23 42 / 6%); }
    .activity-detail-type { display:inline-block; border-radius:999px; background:#137867; color:white; padding:4px 9px; font-size:11px; }.activity-detail-main h1 { margin:12px 0 20px; font-size:32px; }.activity-detail-main dl div { display:grid; grid-template-columns:100px 1fr; border-top:1px solid #d8dee9; padding:12px 0; }.activity-detail-main dt { color:#586477; }.activity-detail-main dd { margin:0; }.activity-detail-card aside h2 { font-size:16px; margin:0 0 12px; }.activity-detail-card aside .btn { margin-bottom:8px; color:inherit; }.activity-action-bar { display:flex; justify-content:flex-end; gap:8px; margin-top:16px; }
    @media(max-width:760px){.activity-detail-card{grid-template-columns:1fr}.activity-detail-main dl div{grid-template-columns:1fr}}
  `]
})
export class ActivityDetailComponent implements OnInit {
  protected readonly activity = signal<ScoutsActivity | null>(null);
  protected readonly state = signal<'loading' | 'error' | 'data'>('loading');
  protected readonly error = signal('');
  protected readonly copied = signal(false);

  private type: 'meeting' | 'event' = 'meeting';
  private id = '';

  constructor(private readonly route: ActivatedRoute) {}

  ngOnInit(): void {
    this.route.paramMap.subscribe((params) => {
      const type = params.get('type');
      this.type = type === 'event' ? 'event' : 'meeting';
      this.id = params.get('id') ?? '';
      void this.load();
    });
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    try {
      this.activity.set(await api.getScoutsActivity(this.type, this.id));
      this.state.set('data');
    } catch (error) {
      this.error.set(error instanceof Error ? error.message : 'The activity could not be loaded.');
      this.state.set('error');
    }
  }

  protected async download(attachmentId: string, name: string): Promise<void> {
    try {
      const blob = await api.getScoutsAttachment(this.type, this.id, attachmentId);
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = `${name}.pdf`;
      link.click();
      URL.revokeObjectURL(url);
    } catch (error) {
      this.error.set(error instanceof Error ? error.message : 'The attachment could not be downloaded.');
    }
  }

  protected async copyPermalink(): Promise<void> {
    await navigator.clipboard?.writeText(window.location.href);
    this.copied.set(true);
  }

  protected formattedDate(value: string): string {
    return new Intl.DateTimeFormat('en-GB', { dateStyle: 'full', timeStyle: 'short', timeZone: 'UTC' }).format(new Date(value));
  }
}
