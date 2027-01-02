import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { LucideExternalLink, LucideFileText } from '@lucide/angular';
import qrcode from 'qrcode-generator';
import { api } from '../../core/api';
import type { ScoutsSectionFile, UpcomingMeetingSchedule, UpcomingScoutsActivityDetail, UpcomingScoutsKitItem } from '../../core/api-contract';
import { ApiRequestError } from '../../core/live-api';
import { markdownSourceText } from './activity-description';
import { ScoutsActivityCardComponent } from './scouts-activity-card.component';
import { renderScoutMessage } from './scout-message-format';
import { ScoutsLoadingComponent } from './scouts-loading.component';
import { TermRoadmapComponent } from './term-roadmap.component';

@Component({
  selector: 'app-upcoming-activity-detail',
  imports: [RouterLink, ScoutsActivityCardComponent, ScoutsLoadingComponent, TermRoadmapComponent, LucideExternalLink, LucideFileText],
  template: `
    <div class="detail-page">
      <header class="detail-heading">
        <a class="back-link" [routerLink]="['/']" [queryParams]="{ service: '1stmarown-scouts' }">← Back to programme</a>
        <div class="detail-actions">
          @if (leaderAccess() === 'leader') {
            <button class="btn btn-outline btn-sm" type="button"
              [disabled]="state() !== 'data' || (activity()?.activity?.type === 'meeting' && (scheduleState() === 'idle' || scheduleState() === 'loading'))"
              (click)="print()">Print</button>
          }
          <a class="btn btn-primary btn-sm" href="https://www.onlinescoutmanager.co.uk/login.php" target="_blank" rel="noreferrer">
            Parent Portal <svg lucideExternalLink [size]="15" aria-hidden="true"></svg>
          </a>
        </div>
      </header>
      @if (state() === 'loading') {
        <div class="detail-loading"><app-scouts-loading label="Loading activity" /></div>
      } @else if (state() === 'error') {
        <div class="detail-error alert alert-error" role="alert">
          <div><strong>Activity unavailable</strong><p>{{ error() }}</p></div>
          <button class="btn btn-sm" type="button" [disabled]="retryBlocked()" (click)="load()">Try again</button>
        </div>
      } @else if (activity(); as item) {
        <div class="detail-grid">
          <div class="detail-main">
            <app-scouts-activity-card class="printable-activity" [activity]="item.activity" [detail]="true" [hasFiles]="files().length > 0"
              [atHomeEnabled]="item.activity.atHomeEnabled === true" [description]="item.description"
              [maximumAttendees]="item.maximumAttendees" [attendanceLimitUnavailable]="item.attendanceLimitUnavailable" />
            @if (leaderAccess() === 'leader' && item.activity.type === 'meeting') {
              <section class="schedule-card" aria-labelledby="schedule-heading">
                <h2 id="schedule-heading">Schedule</h2>
                @if (scheduleState() === 'idle' || scheduleState() === 'loading') {
                  <app-scouts-loading size="sm" label="Loading schedule" />
                } @else if (scheduleState() === 'error') {
                  <p role="alert">Meeting schedule is unavailable. Please try again.</p>
                  <button class="btn btn-sm" type="button" (click)="loadSchedule()">Try again</button>
                } @else {
                  @for (section of scheduleSections(); track section.heading) {
                    <h3>{{ section.heading }}</h3>
                    @if (section.notes) {
                      <div class="activity-description-markdown" [innerHTML]="renderMarkdown(section.notes)"></div>
                    } @else {
                      <p>Not provided.</p>
                    }
                  }
                }
              </section>
              @if (scheduleState() === 'loaded') {
                @if (schedule()?.activities; as activities) {
                  @for (activity of activities; track activity.id) {
                    <section class="meeting-activity-card">
                      <h2>{{ activity.title }}</h2>
                      @if (activity.description) { <h3>Description</h3><div class="activity-description-markdown" [innerHTML]="renderMarkdown(activity.description)"></div> }
                      @if (activity.resources) { <h3>Resources</h3><div class="activity-description-markdown" [innerHTML]="renderMarkdown(activity.resources)"></div> }
                      @if (activity.instructions) { <h3>Instructions</h3><div class="activity-description-markdown" [innerHTML]="renderMarkdown(activity.instructions)"></div> }
                    </section>
                  }
                } @else {
                  <section class="meeting-activity-card">
                    <p role="alert">Meeting activities are unavailable. Please try again.</p>
                    <button class="btn btn-sm" type="button" (click)="loadSchedule()">Try again</button>
                  </section>
                }
              }
            }
            @if (item.activity.atHomeEnabled === true) {
              <section class="at-home-card" aria-labelledby="at-home-heading">
                <h2 id="at-home-heading">Participate at Home</h2>
                @if (item.atHome; as home) {
                  @if (home.introduction) { <div class="at-home-introduction activity-description-markdown" [innerHTML]="renderMarkdown(home.introduction)"></div> }
                  <ul class="at-home-links">
                    @for (activity of home.activities; track activity.id) {
                      <li><a [routerLink]="['/scouts/upcoming', item.activity.type, item.activity.id, 'at-home', activity.id]"
                        [queryParams]="{ service: '1stmarown-scouts' }">{{ activity.title }}</a></li>
                    } @empty {
                      <li>No activities listed.</li>
                    }
                  </ul>
                  <div class="print-at-home">
                    @for (activity of home.activities; track activity.id) {
                      <section>
                        <h3>{{ activity.title }}</h3>
                        @if (activity.description) { <h4>Description</h4><div class="activity-description-markdown" [innerHTML]="renderMarkdown(activity.description)"></div> }
                        @if (activity.resources) { <h4>Resources</h4><div class="activity-description-markdown" [innerHTML]="renderMarkdown(activity.resources)"></div> }
                        @if (activity.instructions) { <h4>Instructions</h4><div class="activity-description-markdown" [innerHTML]="renderMarkdown(activity.instructions)"></div> }
                      </section>
                    } @empty {
                      <p>No activities listed.</p>
                    }
                  </div>
                } @else {
                  <p role="alert">At-home activities are unavailable. Please try again.</p>
                  <button class="btn btn-sm" type="button" [disabled]="retryBlocked()" (click)="load()">Try again</button>
                }
              </section>
            }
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
            <app-term-roadmap [activityDate]="item.activity.date" [activityType]="item.activity.type" />
          </div>
          <div class="detail-side">
          <section class="helper-card" [class.helper-needed]="item.activity.needsHelpers === true"
            [class.helper-welcome]="item.activity.needsHelpers === false" aria-labelledby="helper-heading">
            <h2 id="helper-heading">Adult helpers</h2>
            @if (item.activity.needsHelpers === true) {
              <p>We need more adult helpers for this activity.</p>
            } @else if (item.activity.needsHelpers === false) {
              <p>We have enough adult helpers, but more are always welcome.</p>
            } @else {
              <p>Helper availability is currently unavailable.</p>
            }
            @if (item.activity.helpersRequired != null) {
              <p>We have requested {{ item.activity.helpersRequired }} {{ item.activity.helpersRequired === 1 ? 'adult' : 'adults' }}.</p>
            } @else {
              <p>The number of adults requested is currently unavailable.</p>
            }
            <p>Arrange to help with Leaders through <a href="https://www.onlinescoutmanager.co.uk/login.php" target="_blank" rel="noreferrer">Parent Portal</a> or WhatsApp.</p>
          </section>
          @if (leaderAccess() === 'leader' && item.activity.type === 'meeting') {
            <section class="staffing-card" aria-labelledby="staffing-heading">
              <h2 id="staffing-heading">Meeting staffing</h2>
              @if (scheduleState() === 'idle' || scheduleState() === 'loading') {
                <app-scouts-loading size="sm" label="Loading meeting staffing" />
              } @else if (scheduleState() === 'error' || !schedule()?.staffing) {
                <p role="alert">Meeting staffing is unavailable. Please try again.</p>
                <button class="btn btn-sm" type="button" (click)="loadSchedule()">Try again</button>
              } @else if (schedule()?.staffing; as staffing) {
                <h3>Leader in charge</h3>
                <p>@if (!staffing.leaderNameAvailable) { Unavailable } @else { {{ staffing.leaderName || 'Not assigned' }} }</p>
                @if (staffing.leaderNotes) { <h4>Notes</h4><div class="activity-description-markdown" [innerHTML]="renderMarkdown(staffing.leaderNotes)"></div> }
                <h3>Additional adults required</h3>
                <p>{{ staffing.adultsRequired === null ? 'Unavailable' : staffing.adultsRequired }}</p>
                @if (staffing.adultNotes) { <h4>Notes</h4><div class="activity-description-markdown" [innerHTML]="renderMarkdown(staffing.adultNotes)"></div> }
                @if (!staffing.leaderNameAvailable) {
                  <button class="btn btn-sm" type="button" (click)="loadSchedule()">Retry leader lookup</button>
                }
              }
            </section>
          }
          @if (leaderAccess() === 'guest' || leaderAccess() === 'other') {
            <section class="leader-card" aria-labelledby="leader-heading">
              <h2 id="leader-heading">For Leaders</h2>
              <p>Leaders with a scouting account can see extra information and use tools such as printing, scores management and request tracking.</p>
              <a class="btn btn-primary btn-sm" routerLink="/signin">{{ leaderAccess() === 'guest' ? 'Sign in' : 'Sign in with a Leader account' }}</a>
            </section>
          } @else if (leaderAccess() === 'error') {
            <section class="leader-card" role="status">
              <p>Leader access could not be checked.</p>
              <button class="btn btn-outline btn-sm" type="button" (click)="loadLeaderAccess()">Try again</button>
            </section>
          }
          @if (item.activity.type === 'event') {
            <section class="booking-card" aria-labelledby="booking-heading">
              <h2 id="booking-heading">How to book</h2>
              <p>Let us know your Scout will be attending in Parent Portal.</p>
              @if (item.bookingSettings; as settings) {
                <dl>
                  <dt>Booking confirmation deadline</dt>
                  <dd>@if (!settings.confirmationDeadlineAvailable) { Unavailable } @else if (settings.confirmationDeadline; as deadline) {
                    <time [attr.datetime]="deadline">{{ formatBookingDate(deadline) }}</time>
                  } @else { No deadline set }</dd>
                  <dt>Changes before deadline</dt>
                  <dd>@if (settings.allowChanges === null) { Unavailable } @else if (settings.allowChanges) { Allowed } @else { Not allowed }</dd>
                </dl>
              } @else {
                <p role="status">Booking settings are unavailable. Please use Parent Portal.</p>
              }
            </section>
          }
          @if (filesState() === 'loading' || filesState() === 'error' || files().length > 0) {
            <section class="files-card" aria-labelledby="activity-files-heading">
              <h2 id="activity-files-heading">Files</h2>
              @if (filesState() === 'loading') {
                <app-scouts-loading size="sm" label="Loading files" />
              } @else if (filesState() === 'error') {
                <p role="alert">Files are unavailable. Please try again or use Parent Portal.</p>
                <button class="btn btn-sm" type="button" (click)="loadFiles()">Try again</button>
              } @else {
                @if (fileError()) { <p role="alert">{{ fileError() }}</p> }
                <ul>
                  @for (file of files(); track file.id) {
                    <li><button type="button" class="file-download" [disabled]="downloadingFile() !== null" (click)="downloadFile(file)">
                      <svg lucideFileText [size]="18" aria-hidden="true"></svg>
                      <span>{{ file.name }} @if (downloadingFile() === file.id) { (Downloading…) }</span>
                    </button></li>
                  }
                </ul>
              }
            </section>
          }
          <aside class="share-card" aria-labelledby="share-heading">
            <h2 id="share-heading">Share</h2>
            <p>You can share this link with anyone. Anyone with the link can view this activity.</p>
            <label for="activity-share-link">Activity link</label>
            <div class="share-link">
              <input #shareLink id="activity-share-link" type="text" readonly [value]="shareUrl()" (focus)="shareLink.select()">
              <button class="btn btn-primary btn-sm" type="button" (click)="copyLink()">Copy</button>
            </div>
            <a class="btn btn-primary btn-sm whatsapp-share" [href]="whatsAppUrl()" target="_blank" rel="noopener noreferrer">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
                <path d="M17.472 14.382c-.297-.149-1.758-.867-2.03-.967-.273-.099-.471-.148-.67.15-.197.297-.767.966-.94 1.164-.173.199-.347.223-.644.075-.297-.15-1.255-.463-2.39-1.475-.883-.788-1.48-1.761-1.653-2.059-.173-.297-.018-.458.13-.606.134-.133.298-.347.446-.52.149-.174.198-.298.298-.497.099-.198.05-.371-.025-.52-.075-.149-.669-1.612-.916-2.207-.242-.579-.487-.5-.669-.51-.173-.008-.371-.01-.57-.01-.198 0-.52.074-.792.372-.272.297-1.04 1.016-1.04 2.479 0 1.462 1.065 2.875 1.213 3.074.149.198 2.096 3.2 5.077 4.487.709.306 1.262.489 1.694.625.712.227 1.36.195 1.871.118.571-.085 1.758-.719 2.006-1.413.248-.694.248-1.289.173-1.413-.074-.124-.272-.198-.57-.347m-5.421 7.403h-.004a9.87 9.87 0 01-5.031-1.378l-.361-.214-3.741.982.998-3.648-.235-.374a9.86 9.86 0 01-1.51-5.26c.001-5.45 4.436-9.884 9.888-9.884 2.64 0 5.122 1.03 6.988 2.898a9.825 9.825 0 012.893 6.994c-.003 5.45-4.437 9.884-9.885 9.884m8.413-18.297A11.815 11.815 0 0012.05 0C5.495 0 .16 5.335.157 11.892c0 2.096.547 4.142 1.588 5.945L.057 24l6.305-1.654a11.882 11.882 0 005.683 1.448h.005c6.554 0 11.89-5.335 11.893-11.893a11.821 11.821 0 00-3.48-8.413Z"></path>
              </svg>
              Share on WhatsApp
            </a>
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
        </div>
      }
    </div>
  `,
  styles: [`
    .detail-page { max-width:1320px; margin:0 auto; }
    .detail-heading { display:flex; flex-wrap:wrap; justify-content:space-between; align-items:center; gap:12px; margin-bottom:18px; }
    .detail-actions { display:flex; flex-wrap:wrap; align-items:center; gap:8px; }
    .back-link { color:var(--workspace-accent-text); text-decoration:underline; }
    .detail-grid { display:grid; grid-template-columns:minmax(0,70fr) minmax(0,30fr); gap:16px; align-items:start; }
    .detail-main,.detail-side { display:flex; flex-direction:column; gap:16px; min-width:0; }
    .share-card,.kit-card,.booking-card,.files-card,.at-home-card,.helper-card,.leader-card,.schedule-card,.meeting-activity-card,.staffing-card { border:1px solid #d8dee9; border-radius:10px; background:#fff; color:#172033; padding:16px; }
    .share-card h2,.kit-card h2,.booking-card h2,.files-card h2,.at-home-card h2,.helper-card h2,.leader-card h2,.schedule-card h2,.meeting-activity-card h2,.staffing-card h2 { margin:0; font-size:17px; }
    .schedule-card h3 { margin:14px 0 4px; color:var(--scouts-meeting-colour); font-size:14px; font-weight:700; text-transform:uppercase; }
    .schedule-card h3 ~ h3 { border-top:1px solid #d8dee9; padding-top:14px; }
    .schedule-card p, .schedule-card .activity-description-markdown { overflow-wrap:anywhere; }
    .meeting-activity-card h3 { margin:14px 0 4px; color:var(--scouts-meeting-colour); font-size:14px; font-weight:700; text-transform:uppercase; }
    .meeting-activity-card .activity-description-markdown { overflow-wrap:anywhere; }
    .staffing-card h3 { margin:12px 0 4px; color:var(--scouts-meeting-colour); font-size:14px; font-weight:700; }
    .staffing-card h4 { margin:8px 0 4px; font-size:13px; font-weight:700; }
    .staffing-card p, .staffing-card .activity-description-markdown { overflow-wrap:anywhere; }
    .leader-card p { margin:10px 0; font-size:13px; line-height:1.45; }
    .helper-card.helper-needed { background:#fff7ed; border-color:#fdba74; }
    .helper-card.helper-welcome { background:#f0fdf4; border-color:#86efac; }
    .helper-card p { margin:10px 0 0; font-size:13px; line-height:1.45; }
    .helper-card a { color:inherit; text-decoration:underline; }
    .at-home-card p { margin:10px 0; white-space:pre-wrap; overflow-wrap:anywhere; }
    .at-home-card ul { margin:10px 0 0; padding-left:20px; }
    .at-home-card a { color:#315ca8; text-decoration:underline; }
    .print-at-home { display:none; }
    .files-card p { margin:10px 0; font-size:13px; }
    .files-card ul { margin:10px 0 0; padding:0; list-style:none; }
    .files-card li + li { margin-top:8px; }
    .file-download { display:flex; align-items:flex-start; gap:8px; max-width:100%; color:#315ca8; text-align:left; text-decoration:underline; overflow-wrap:anywhere; cursor:pointer; }
    .file-download svg { flex:none; }
    .file-download span { min-width:0; }
    .file-download:disabled { opacity:.6; cursor:wait; }
    .booking-card dl { margin:12px 0 0; font-size:13px; }
    .booking-card dt { font-weight:700; margin-top:10px; }
    .booking-card dt:first-child { margin-top:0; }
    .booking-card dd { margin:3px 0 0; }
    .booking-card p { margin:10px 0 0; font-size:13px; }
    .share-card p { margin:10px 0; font-size:13px; line-height:1.45; }
    .share-card label { display:block; font-size:12px; font-weight:700; margin-bottom:5px; }
    .share-link { display:flex; gap:6px; min-width:0; }
    .share-link input { min-width:0; width:100%; border:1px solid #cbd5e1; border-radius:6px; padding:6px 8px; background:#f8fafc; color:#172033; font-size:12px; }
    .share-link button { flex-shrink:0; }
    .whatsapp-share { margin-top:12px; }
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
    @media print {
      .detail-heading, app-term-roadmap, .share-card, .leader-card, .helper-card, .at-home-links, .at-home-card button,
      .files-card button:not(.file-download), .schedule-card button, .meeting-activity-card button, .staffing-card button { display:none; }
      .detail-grid { display:block; }
      .detail-main, .detail-side { display:block; }
      .kit-card, .at-home-card, .helper-card, .booking-card, .files-card, .schedule-card, .meeting-activity-card, .staffing-card { margin-top:12px; }
      .schedule-card h3, .meeting-activity-card h3, .staffing-card h3 { color:#000; }
      .print-at-home { display:block; }
      .print-at-home h3 { margin:12px 0 4px; font-size:15px; font-weight:700; }
      .print-at-home h4 { margin:8px 0 4px; font-weight:700; }
      .print-at-home section { overflow-wrap:anywhere; }
    }
  `]
})
export class UpcomingActivityDetailComponent implements OnInit {
  protected print(): void {
    window.print();
  }
  protected renderMarkdown(value: string): string {
    return renderScoutMessage(markdownSourceText(value));
  }
  protected formatBookingDate(date: string): string {
    return new Intl.DateTimeFormat('en-GB', { dateStyle: 'long', timeZone: 'UTC' }).format(new Date(`${date}T00:00:00Z`));
  }
  protected readonly activity = signal<UpcomingScoutsActivityDetail | null>(null);
  protected readonly files = signal<ScoutsSectionFile[]>([]);
  protected readonly filesState = signal<'idle' | 'loading' | 'error' | 'data'>('idle');
  protected readonly fileError = signal('');
  protected readonly downloadingFile = signal<string | null>(null);
  protected readonly shareUrl = computed(() => {
    const item = this.activity()?.activity;
    if (!item) return '';
    const path = this.router.serializeUrl(this.router.createUrlTree(
      ['/scouts/upcoming', item.type, item.id],
      { queryParams: { app: 'scouting', service: '1stmarown-scouts', src: 'share', typ: 'link' } }));
    return new URL(path, window.location.origin).href;
  });
  protected readonly whatsAppUrl = computed(() => {
    const item = this.activity()?.activity;
    if (!item) return '';
    const path = this.router.serializeUrl(this.router.createUrlTree(
      ['/scouts/upcoming', item.type, item.id],
      { queryParams: { app: 'scouting', service: '1stmarown-scouts', src: 'whatsapp', typ: 'vanilla' } }));
    const url = new URL(path, 'https://apps.programx.co.uk').href;
    const date = new Intl.DateTimeFormat('en-GB', { dateStyle: 'long', timeZone: 'UTC' }).format(new Date(item.date));
    const time = item.startTime ? ` ${item.startTime}${item.endTime ? ` – ${item.endTime}` : ''}` : ', time to be confirmed';
    const message = `Our next ${item.type} is *"${item.title}"* on *${date}${time}*.\n\n` +
      `You can find more details about this ${item.type} by visiting: \n${url}\n\n` +
      'We look forward to seeing your Scout!';
    return `https://wa.me/?text=${encodeURIComponent(message)}`;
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
  protected readonly leaderAccess = signal<'loading' | 'guest' | 'other' | 'leader' | 'error'>('loading');
  protected readonly scheduleState = signal<'idle' | 'loading' | 'loaded' | 'error'>('idle');
  protected readonly schedule = signal<UpcomingMeetingSchedule | null>(null);
  protected readonly scheduleSections = computed(() => {
    const schedule = this.schedule();
    return schedule ? [
      { heading: 'Preparation', notes: schedule.preparation },
      { heading: 'Start of meeting', notes: schedule.startOfMeeting },
      { heading: 'Games', notes: schedule.games },
      { heading: 'Activity', notes: schedule.activity },
      { heading: 'End of meeting', notes: schedule.endOfMeeting }
    ] : [];
  });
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
    void this.loadLeaderAccess();
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.copyState.set('idle');
      const type = params.get('type');
      this.type = type === 'meeting' || type === 'event' ? type : null;
      this.id = params.get('id') ?? '';
      void this.load();
    });
  }

  protected async loadLeaderAccess(): Promise<void> {
    this.leaderAccess.set('loading');
    try {
      const identity = await api.getCurrentUser();
      if (!this.destroyRef.destroyed) {
        this.leaderAccess.set(!identity ? 'guest' : identity.roles?.includes('scouting') ? 'leader' : 'other');
        if (this.leaderAccess() === 'leader') void this.loadSchedule();
      }
    } catch {
      if (!this.destroyRef.destroyed) this.leaderAccess.set('error');
    }
  }

  protected async loadSchedule(): Promise<void> {
    const item = this.activity()?.activity;
    if (this.leaderAccess() !== 'leader' || item?.type !== 'meeting' || this.scheduleState() === 'loading') return;
    const requestId = this.requestId;
    this.scheduleState.set('loading');
    this.schedule.set(null);
    try {
      const schedule = await api.getMeetingSchedule(item.id);
      if (requestId !== this.requestId || this.destroyRef.destroyed) return;
      this.schedule.set(schedule);
      this.scheduleState.set('loaded');
    } catch {
      if (requestId === this.requestId && !this.destroyRef.destroyed) this.scheduleState.set('error');
    }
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
    this.schedule.set(null);
    this.scheduleState.set('idle');
    this.files.set([]);
    this.filesState.set('idle');
    this.fileError.set('');
    this.downloadingFile.set(null);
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
      void this.loadSchedule();
      void this.loadFiles();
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

  protected async loadFiles(): Promise<void> {
    const item = this.activity()?.activity;
    if (!item) return;
    const requestId = this.requestId;
    this.filesState.set('loading');
    this.fileError.set('');
    try {
      const files = await api.listUpcomingScoutsFiles(item.type, item.id);
      if (requestId !== this.requestId || this.destroyRef.destroyed) return;
      this.files.set(files);
      this.filesState.set('data');
    } catch {
      if (requestId !== this.requestId || this.destroyRef.destroyed) return;
      this.files.set([]);
      this.filesState.set('error');
    }
  }

  protected async downloadFile(file: ScoutsSectionFile): Promise<void> {
    const item = this.activity()?.activity;
    if (!item || this.downloadingFile() !== null) return;
    const requestId = this.requestId;
    this.fileError.set('');
    this.downloadingFile.set(file.id);
    try {
      const blob = await api.getUpcomingScoutsFile(item.type, item.id, file.id);
      if (requestId !== this.requestId || this.destroyRef.destroyed) return;
      const url = URL.createObjectURL(blob);
      try {
        const link = document.createElement('a');
        link.href = url;
        link.download = file.name;
        link.click();
      } finally {
        URL.revokeObjectURL(url);
      }
    } catch {
      if (requestId === this.requestId && !this.destroyRef.destroyed)
        this.fileError.set('The file could not be downloaded. Please try again or use Parent Portal.');
    } finally {
      if (requestId === this.requestId && !this.destroyRef.destroyed) this.downloadingFile.set(null);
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
