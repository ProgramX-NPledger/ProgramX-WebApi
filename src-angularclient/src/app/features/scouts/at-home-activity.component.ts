import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { api } from '../../core/api';
import type { UpcomingScoutsAtHomeActivity } from '../../core/api-contract';
import { plainText } from './plain-text';
import { renderScoutMessage } from './scout-message-format';
import { ScoutsLoadingComponent } from './scouts-loading.component';

@Component({
  selector: 'app-at-home-activity',
  imports: [RouterLink, ScoutsLoadingComponent],
  template: `
    <div class="page">
      <a class="back-link" [routerLink]="['/scouts/upcoming', type(), parentId()]"
        [queryParams]="{ service: '1stmarown-scouts' }">← Back to meeting or event</a>
      @if (state() === 'loading') {
        <app-scouts-loading label="Loading activity" />
      } @else if (state() === 'error') {
        <section class="card" role="alert">
          <h1>Activity unavailable</h1>
          <p>{{ error() }}</p>
          <button type="button" class="btn btn-sm" (click)="load()">Try again</button>
        </section>
      } @else if (activity(); as item) {
        <article class="card">
          <h1>{{ item.title }}</h1>
          @if (item.description) { <section><h2>Description</h2><div class="activity-description-markdown" [innerHTML]="renderMarkdown(item.description)"></div></section> }
          @if (item.resources) { <section><h2>Resources</h2><div class="activity-description-markdown" [innerHTML]="renderMarkdown(item.resources)"></div></section> }
          @if (item.instructions) { <section><h2>Instructions</h2><div class="activity-description-markdown" [innerHTML]="renderMarkdown(item.instructions)"></div></section> }
        </article>
      }
    </div>
  `,
  styles: [`
    .page { max-width:1320px; margin:0 auto; }
    .back-link { color:var(--workspace-accent-text); text-decoration:underline; }
    .card { margin-top:18px; border:1px solid #d8dee9; border-radius:10px; background:#fff; color:#172033; padding:16px; }
    h1 { margin:0; font-size:22px; font-weight:700; }
    h2 { margin:18px 0 0; font-size:17px; }
    p { margin:10px 0; white-space:pre-wrap; overflow-wrap:anywhere; line-height:1.5; }
  `]
})
export class AtHomeActivityComponent implements OnInit {
  protected renderMarkdown(value: string): string {
    return renderScoutMessage(plainText(value));
  }
  protected readonly type = signal<'meeting' | 'event' | null>(null);
  protected readonly parentId = signal('');
  protected readonly activity = signal<UpcomingScoutsAtHomeActivity | null>(null);
  protected readonly state = signal<'loading' | 'error' | 'data'>('loading');
  protected readonly error = signal('');
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private activityId = '';
  private requestId = 0;

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const type = params.get('type');
      this.type.set(type === 'meeting' || type === 'event' ? type : null);
      this.parentId.set(params.get('id') ?? '');
      this.activityId = params.get('activityId') ?? '';
      void this.load();
    });
  }

  protected async load(): Promise<void> {
    const requestId = ++this.requestId;
    const type = this.type();
    const id = this.parentId();
    const activityId = this.activityId;
    this.activity.set(null);
    this.state.set('loading');
    if (!type || !/^\d{1,20}$/.test(id) || !/^\d{1,20}$/.test(activityId)) {
      this.error.set('The activity link is invalid.');
      this.state.set('error');
      return;
    }
    try {
      const detail = await api.getUpcomingScoutsActivity(type, id);
      if (requestId !== this.requestId || this.destroyRef.destroyed) return;
      if (detail.atHomeUnavailable || (detail.activity.atHomeEnabled === true && !detail.atHome)) {
        this.error.set('At-home activities are unavailable. Please try again.');
        this.state.set('error');
        return;
      }
      const activity = detail.activity.atHomeEnabled === true
        ? detail.atHome?.activities.find(item => item.id === activityId) : undefined;
      if (!activity) {
        this.error.set('This activity is not available for participation at home.');
        this.state.set('error');
        return;
      }
      this.activity.set(activity);
      this.state.set('data');
    } catch (error) {
      if (requestId !== this.requestId || this.destroyRef.destroyed) return;
      this.error.set(error instanceof Error ? error.message : 'The activity could not be loaded.');
      this.state.set('error');
    }
  }
}
