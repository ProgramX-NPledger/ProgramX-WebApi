import { Component, OnDestroy, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { api } from '../../core/api';
import type { ScoutMessage } from '../../core/api-contract';
import { formatScoutMessageDate, renderScoutMessage } from './scout-message-format';

@Component({
  selector: 'app-scout-messages-panel',
  imports: [RouterLink],
  template: `
    @if (isManager()) {
      <div class="message-actions">
        <a class="btn btn-outline btn-sm" routerLink="/scouts/messages">Edit messages</a>
      </div>
    }
    @if (identityError()) {
      <p class="alert alert-warning" role="status">{{ identityError() }}</p>
    }
    @if (error()) {
      <div class="alert alert-error" role="alert">
        <span>{{ error() }}</span>
        <button class="btn btn-sm" type="button" (click)="loadMessages()">Try again</button>
      </div>
    } @else if (messages().length > 0) {
      <section class="scout-messages-card" aria-labelledby="scout-messages-heading">
        <h2 id="scout-messages-heading">From your Leaders and Trustees</h2>
        @for (message of messages(); track message.id) {
          <article class="scout-message">
            <h3>{{ message.heading }}</h3>
            <p class="scout-message-meta">
              {{ message.author }} · <time [attr.datetime]="message.postedAt">{{ formatDate(message.postedAt) }}</time>
              @if (isManager() && message.expiresAt) {
                <span class="scout-message-expiry">· Expires <time [attr.datetime]="message.expiresAt">{{ formatDate(message.expiresAt).replace(',', '') }}</time></span>
              }
            </p>
            <div class="scout-message-body activity-description-markdown" [innerHTML]="message.html"></div>
          </article>
        }
      </section>
    }
  `,
  styles: [`
    .message-actions { display:flex; justify-content:flex-end; margin-bottom:12px; }
    .scout-messages-card { margin-bottom:20px; padding:18px; border:1px solid #d8dee9; border-radius:10px; background:var(--color-base-100); color:var(--color-base-content); }
    .scout-messages-card h2 { margin:0 0 12px; font-size:17px; }
    .scout-message + .scout-message { border-top:1px solid color-mix(in srgb, var(--color-base-content) 15%, transparent); padding-top:14px; margin-top:14px; }
    .scout-message h3 { margin:0; font-size:15px; font-weight:700; }
    .scout-message-meta { margin:4px 0 8px; color:color-mix(in srgb, var(--color-base-content) 65%, transparent); font-size:12px; }
    .scout-message-expiry { padding-left:6px; }
    .scout-message-body { overflow-wrap:anywhere; }
    .scout-message-body :where(a) { text-decoration:underline; }
    .alert { margin-bottom:16px; }
  `]
})
export class ScoutMessagesPanelComponent implements OnInit, OnDestroy {
  protected readonly messages = signal<(ScoutMessage & { html: string })[]>([]);
  protected readonly isManager = signal(false);
  protected readonly identityError = signal('');
  protected readonly error = signal('');
  protected readonly formatDate = formatScoutMessageDate;
  private expiryTimer?: ReturnType<typeof setTimeout>;
  private destroyed = false;

  ngOnInit(): void {
    void this.loadMessages();
    void this.loadIdentity();
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    clearTimeout(this.expiryTimer);
  }

  protected async loadMessages(): Promise<void> {
    this.error.set('');
    try {
      const result = await api.listScoutMessages();
      if (this.destroyed) return;
      this.messages.set(result.map(message => ({ ...message, html: renderScoutMessage(message.body) })));
      this.scheduleExpiry();
    } catch {
      if (!this.destroyed) this.error.set('Messages are unavailable. Please try again.');
    }
  }

  private async loadIdentity(): Promise<void> {
    try {
      const identity = await api.getCurrentUser();
      if (!this.destroyed) this.isManager.set(identity?.roles?.includes('scouting') ?? false);
    } catch {
      if (!this.destroyed) this.identityError.set('Message management access could not be checked.');
    }
  }

  private scheduleExpiry(): void {
    clearTimeout(this.expiryTimer);
    const now = Date.now();
    this.messages.update(messages => messages.filter(message => !message.expiresAt || Date.parse(message.expiresAt) > now));
    const dates = this.messages().flatMap(message => message.expiresAt ? [Date.parse(message.expiresAt)] : []);
    if (dates.length > 0) {
      const delay = Math.min(Math.max(0, Math.min(...dates) - now), 2147483647);
      this.expiryTimer = setTimeout(() => this.scheduleExpiry(), delay);
    }
  }
}
