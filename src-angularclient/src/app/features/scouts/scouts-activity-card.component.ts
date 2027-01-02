import { Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LucideHouse, LucidePaperclip } from '@lucide/angular';
import type { ActivityExtraKind, UpcomingScoutsActivity } from '../../core/api-contract';
import { activityDescription } from './activity-description';

export type ActivityExtraState = Record<ActivityExtraKind, { status: 'loading' | 'loaded' | 'error'; correlationId?: string }>;

@Component({
  selector: 'app-scouts-activity-card',
  imports: [RouterLink, LucideHouse, LucidePaperclip],
  template: `
    @let item = activity();
    <article class="activity-card">
      <div class="activity-type" [class.event]="item.type === 'event'">{{ item.type }}</div>
      <div class="activity-body">
        <div class="activity-date-column">
          <time class="activity-date" [attr.datetime]="item.date" [attr.aria-label]="formattedDate(item.date)">
            <span class="activity-weekday">{{ weekday(item.date) }}</span>
            <strong>{{ day(item.date) }}</strong>
            <span class="activity-month">{{ month(item.date) }}</span>
          </time>
          @if (item.type === 'event' && item.durationDays !== null && item.durationDays > 1) {
            <span class="activity-duration">{{ item.durationDays }} days</span>
          }
        </div>
        <div class="activity-copy">
          @if (detail()) { <h1>{{ item.title }}</h1> } @else {
            <h3><a [routerLink]="['/scouts/upcoming', item.type, item.id]">{{ item.title }}</a></h3>
          }
          <p>{{ formattedTime(item.startTime, item.endTime) }}</p>
          @if (extraState()?.badges?.status === 'loading') {
            <div class="activity-skeleton" role="status" aria-label="Loading badges">Loading badges…</div>
          }
          @if (item.badges?.length) {
            <div class="activity-badges" role="group" aria-label="Linked badges">
              @for (badge of item.badges; track $index) {
                <img [src]="badge.imageUrl" [alt]="badge.name" [title]="badge.name" width="30" height="30" loading="lazy" referrerpolicy="no-referrer">
              }
            </div>
          }
          @if (extraState()?.description?.status === 'loading') {
            <div class="activity-skeleton" role="status" aria-label="Loading tags">Loading tags…</div>
          }
          @if (descriptionContent().tags.length) {
            <div class="activity-tags" role="group" aria-label="Activity tags">
              @for (tag of descriptionContent().tags; track tag.toLowerCase()) {
                <span [style.color]="tagColour(tag)">{{ tag }}</span>
              }
            </div>
          }
          @if (hasFiles() || atHomeEnabled()) {
            <div class="activity-indicators">
              @if (hasFiles()) {
                <div class="activity-files"><svg lucidePaperclip [size]="16" aria-hidden="true"></svg><span>Downloadable files</span></div>
              }
              @if (atHomeEnabled()) {
                <div class="activity-at-home"><svg lucideHouse [size]="16" aria-hidden="true"></svg><span>Participate at home</span></div>
              }
            </div>
          }
          @if (extraState()?.files?.status === 'loading') {
            <div class="activity-skeleton" role="status" aria-label="Loading file availability">Loading files…</div>
          }
          @if (extraState()?.['at-home']?.status === 'loading') {
            <div class="activity-skeleton" role="status" aria-label="Loading at-home availability">Loading at-home availability…</div>
          }
        </div>
        @if (detail()) {
          <div class="activity-description">@if (descriptionContent().html) {
            <div class="activity-description-markdown" [innerHTML]="descriptionContent().html"></div>
          } @else {
            No description available. Please use Parent Portal for further details.
          }@if (maximumAttendees() !== null) {
            <p class="attendance-limit"><strong>Maximum attendees: {{ maximumAttendees() }}</strong></p>
          } @else if (attendanceLimitUnavailable()) {
            <p class="attendance-limit" role="status">Attendance limit information is unavailable. Please use Parent Portal.</p>
          }</div>
        } @else {
          <a class="activity-details" [routerLink]="['/scouts/upcoming', item.type, item.id]">More details <span aria-hidden="true">→</span></a>
        }
      </div>
      @if (extraState(); as extras) {
        @for (kind of extraKinds; track kind) {
          @if (extras[kind].status === 'error') {
            <p class="activity-error" role="alert">{{ extraLabel(kind) }} unavailable.
              @if (extras[kind].correlationId; as reference) { Reference: {{ reference }} }
              @else { Reference unavailable. }
              <button type="button" (click)="retryExtra.emit(kind)">Try again</button>
            </p>
          }
        }
      }
      @if (item.needsHelpers === true) { <div class="activity-help">HELP US RUN THIS SESSION <span>SHOW YOU CAN SUPPORT OUR MEMBERS IN PARENT PORTAL</span></div> }
    </article>
  `,
  styles: [`
    .activity-card { overflow:hidden; border:1px solid #d8dee9; border-radius:10px; background:#fff; color:#172033; }
    .activity-type { background:var(--scouts-meeting-colour); color:#fff; padding:6px 14px; font-size:11px; font-weight:800; letter-spacing:.08em; text-transform:uppercase; }
    .activity-type.event { background:var(--scouts-event-colour); }
    .activity-body { display:grid; grid-template-columns:70px minmax(0,1fr); gap:14px; padding:14px; }
    .activity-date-column { align-self:start; }
    .activity-date { align-self:start; overflow:hidden; display:flex; flex-direction:column; align-items:center; border:1px solid #cbd5e1; border-radius:7px; background:#fff; text-align:center; }
    .activity-weekday { padding-top:5px; font-size:11px; font-weight:800; }
    .activity-date strong { font-size:27px; line-height:1.3; }
    .activity-month { align-self:stretch; background:#404a59; color:#fff; font-size:11px; font-weight:800; padding:4px; text-transform:uppercase; }
    .activity-duration { display:block; margin-top:5px; text-align:center; color:#475569; font-size:12px; font-weight:700; }
    .activity-copy h1,.activity-copy h3 { margin:0 0 4px; font-size:18px; font-weight:700; }.activity-copy p { margin:0; color:#586477; font-size:13px; }
    .activity-copy h3 a { color:inherit; font-weight:inherit; text-decoration:none; }
    .activity-copy h3 a:hover { text-decoration:underline; }
    .activity-badges { display:flex; flex-wrap:wrap; gap:4px; margin-top:10px; }.activity-badges img { width:30px; height:30px; object-fit:contain; }
    .activity-tags { display:flex; flex-wrap:wrap; gap:6px; margin-top:10px; }.activity-tags span { border:1px solid currentColor; border-radius:999px; padding:3px 8px; font-size:11px; overflow-wrap:anywhere; }
    .activity-indicators { display:flex; flex-wrap:wrap; gap:8px 18px; margin-top:10px; color:#374151; font-size:13px; }
    .activity-files,.activity-at-home { display:flex; align-items:center; gap:6px; }
    .activity-skeleton { width:max-content; max-width:100%; margin-top:8px; padding:3px 8px; border-radius:4px; background:#e5e7eb; color:#475569; font-size:12px; }
    .activity-error { margin:0; padding:4px 14px; color:#b91c1c; font-size:12px; overflow-wrap:anywhere; }
    .activity-error button { margin-left:6px; text-decoration:underline; font-weight:600; }
    .activity-details { grid-column:2; justify-self:end; color:#315ca8; font-size:13px; font-weight:700; text-decoration:underline; }
    .activity-description { grid-column:1/-1; border-top:1px solid #d8dee9; padding-top:14px; overflow-wrap:anywhere; line-height:1.5; }
    .attendance-limit { margin:12px 0 0; }
    .activity-help { padding:8px 14px; background:#b45309; color:#fff; font-size:12px; font-weight:800; letter-spacing:.04em; }
    .activity-help span { font-weight:400; }
    @media(max-width:760px){ .activity-body{grid-template-columns:60px minmax(0,1fr);} }
    @media print {
      :host(.printable-activity) .activity-card { overflow:visible; }
      :host(.printable-activity) .activity-body { display:block; }
      :host(.printable-activity) .activity-date-column { float:left; width:70px; margin-right:14px; }
      :host(.printable-activity) .activity-copy { margin:0 0 12px 84px; }
      :host(.printable-activity) .activity-description { clear:both; }
      :host(.printable-activity) .activity-help { display:none; }
      :host(.printable-activity) .activity-type, :host(.printable-activity) .activity-type.event,
      :host(.printable-activity) .activity-month { background:#fff; color:#000; }
    }
  `]
})
export class ScoutsActivityCardComponent {
  readonly activity = input.required<UpcomingScoutsActivity>();
  readonly detail = input(false);
  readonly hasFiles = input(false);
  readonly atHomeEnabled = input(false);
  readonly extraState = input<ActivityExtraState | null>(null);
  readonly retryExtra = output<ActivityExtraKind>();
  readonly description = input<string | null>(null);
  readonly maximumAttendees = input<number | null>(null);
  readonly attendanceLimitUnavailable = input(false);
  protected readonly extraKinds: ActivityExtraKind[] = ['description', 'at-home', 'badges', 'files'];

  protected extraLabel(kind: ActivityExtraKind): string {
    return { description: 'Tags', 'at-home': 'At-home availability', badges: 'Badges', files: 'Files' }[kind];
  }

  protected readonly descriptionContent = computed(() =>
    activityDescription(this.detail() ? this.description() : this.activity().description ?? null));

  protected tagColour(tag: string): string {
    const colours = ['#1d4ed8', '#047857', '#7e22ce', '#b45309', '#be123c', '#0e7490'];
    let hash = 0;
    for (const char of tag.toLowerCase()) hash = (Math.imul(hash, 31) + char.codePointAt(0)!) >>> 0;
    return colours[hash % colours.length];
  }

  protected day(value: string): string { return new Intl.DateTimeFormat('en-GB', { day: '2-digit', timeZone: 'UTC' }).format(new Date(value)); }
  protected weekday(value: string): string { return ['SUN', 'MON', 'TUES', 'WED', 'THUR', 'FRI', 'SAT'][new Date(value).getUTCDay()]; }
  protected month(value: string): string { return new Intl.DateTimeFormat('en-GB', { month: 'short', timeZone: 'UTC' }).format(new Date(value)); }
  protected formattedDate(value: string): string { return new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeZone: 'UTC' }).format(new Date(value)); }
  protected formattedTime(start: string | null, end: string | null): string {
    return start ? (end ? `${start} – ${end}` : start) : 'Time to be confirmed';
  }
}
