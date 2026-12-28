import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { api } from '../../core/api';
import type { ScoutMessagePage } from '../../core/api-contract';
import { formatScoutMessageDate } from './scout-message-format';

@Component({
  selector: 'app-scout-messages-page',
  imports: [FormsModule, RouterLink],
  template: `
    <div class="page-content score-page">
      <header class="page-heading">
        <div><p class="eyebrow eyebrow--plain">1st Marown Scouts</p><h1>Messages</h1></div>
        <a class="btn btn-outline" routerLink="/" [queryParams]="{ service: '1stmarown-scouts' }">Back to dashboard</a>
      </header>
      @if (identityLoading()) {
        <div class="empty-state" role="status">Checking message management access…</div>
      } @else if (identityError()) {
        <div class="alert alert-error" role="alert">{{ identityError() }}</div>
      } @else if (!isManager()) {
        <div class="alert alert-warning" role="alert">The scouting role is required to manage messages.</div>
        <a class="btn btn-outline" routerLink="/signin">Sign in</a>
      } @else if (adding()) {
        <section class="score-panel add-panel" aria-labelledby="add-message-heading">
          <div class="section-heading mt-0">
            <div><h2 id="add-message-heading">Add a message</h2><p>Messages are visible to everyone on the Programme dashboard.</p></div>
            <button class="btn btn-outline" type="button" (click)="cancelAdd()">Cancel</button>
          </div>
          @if (error()) { <div class="alert alert-error" role="alert">{{ error() }}</div> }
          <form class="message-form" (ngSubmit)="save()">
            <label><span>Heading</span><input class="input input-bordered" name="heading" maxlength="200" required [(ngModel)]="heading"></label>
            <label><span>Body</span><textarea class="textarea textarea-bordered" name="body" rows="8" maxlength="10000" required [(ngModel)]="body"></textarea><small>Supports Markdown. Images and raw HTML are not displayed.</small></label>
            <label><span>Author</span><input class="input input-bordered" name="author" maxlength="128" required [(ngModel)]="author"></label>
            <label><span>Expiration <small>(optional)</small></span><input class="input input-bordered" type="datetime-local" name="expiration" [(ngModel)]="expiration"><small>Isle of Man local time; daylight saving is applied.</small></label>
            <div class="entry-submit"><span></span><button class="btn btn-primary" type="submit" [disabled]="!heading.trim() || !body.trim() || !author.trim() || saving()">{{ saving() ? 'Saving…' : 'Save message' }}</button></div>
          </form>
        </section>
      } @else {
        <section class="score-panel" aria-labelledby="manage-message-heading">
          <div class="section-heading mt-0">
            <div><h2 id="manage-message-heading">Manage messages</h2><p>Expired messages remain listed until deleted. Times are shown in Isle of Man local time.</p></div>
            <button class="btn btn-primary" type="button" (click)="openAdd()">Add</button>
          </div>
          @if (error()) {
            <div class="alert alert-error" role="alert">
              <span>{{ error() }}</span>
              @if (failedPage(); as retryPage) { <button class="btn btn-sm" type="button" (click)="load(retryPage)">Try again</button> }
            </div>
          }
          @if (success()) { <div class="alert alert-success" role="status">{{ success() }}</div> }
          @if (page(); as currentPage) {
            <div class="table-toolbar">
              <p>{{ currentPage.totalCount }} messages</p>
              <button class="btn btn-error btn-sm" type="button" [disabled]="selectedIds().length === 0 || deleting() || loading()" (click)="deleteSelected()">{{ deleting() ? 'Deleting…' : 'Delete selected (' + selectedIds().length + ')' }}</button>
            </div>
          }
          @if (loading()) {
            <div class="empty-state" role="status">Loading messages…</div>
          } @else if (page(); as result) {
            @if (result.items.length > 0) {
              <div class="table-scroll">
                <table class="score-table">
                  <thead><tr>
                    <th><input type="checkbox" aria-label="Select all messages on this page" [checked]="allSelected()" (change)="togglePage($event)"></th>
                    <th scope="col">Date posted</th><th scope="col">Heading</th><th scope="col">Date expired</th>
                  </tr></thead>
                  <tbody>
                    @for (message of result.items; track message.id) {
                      <tr>
                        <td><input type="checkbox" [attr.aria-label]="'Select message: ' + message.heading" [checked]="selectedIds().includes(message.id)" (change)="toggle(message.id, $event)"></td>
                        <td><time [attr.datetime]="message.postedAt">{{ formatDate(message.postedAt) }}</time></td>
                        <td>{{ message.heading }}</td>
                        <td>@if (message.expiresAt; as expiresAt) { <time [attr.datetime]="expiresAt">{{ formatDate(expiresAt) }}</time> } @else { — }</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
              <nav class="paginator" aria-label="Message pages">
                <span>Page {{ result.page }} of {{ pageCount() }}</span>
                <div>
                  <button class="btn btn-outline btn-sm" type="button" [disabled]="result.page <= 1" (click)="changePage(result.page - 1)">Previous</button>
                  <button class="btn btn-outline btn-sm" type="button" [disabled]="result.page >= pageCount()" (click)="changePage(result.page + 1)">Next</button>
                </div>
              </nav>
            } @else {
              <div class="empty-state">No messages have been added.</div>
            }
          }
        </section>
      }
    </div>
  `,
  styles: [`
    .message-form { display:grid; gap:1rem; margin-top:1rem; }
    .message-form label { display:grid; gap:.4rem; font-weight:700; }
    .message-form label small { font-weight:400; }
    .message-form input, .message-form textarea { width:100%; }
    .alert { margin:1rem 0; }
  `]
})
export class ScoutMessagesPageComponent implements OnInit {
  protected readonly identityLoading = signal(true);
  protected readonly identityError = signal('');
  protected readonly isManager = signal(false);
  protected readonly page = signal<ScoutMessagePage | null>(null);
  protected readonly loading = signal(false);
  protected readonly failedPage = signal<number | null>(null);
  protected readonly adding = signal(false);
  protected readonly saving = signal(false);
  protected readonly deleting = signal(false);
  protected readonly selectedIds = signal<string[]>([]);
  protected readonly error = signal('');
  protected readonly success = signal('');
  protected readonly formatDate = formatScoutMessageDate;
  protected heading = '';
  protected body = '';
  protected author = '';
  protected expiration = '';
  private username = '';
  private requestVersion = 0;

  async ngOnInit(): Promise<void> {
    try {
      const identity = await api.getCurrentUser();
      this.isManager.set(identity?.roles?.includes('scouting') ?? false);
      this.username = identity?.username ?? '';
      if (this.isManager()) await this.load(1);
    } catch {
      this.identityError.set('Message management access could not be checked. Please try again.');
    } finally {
      this.identityLoading.set(false);
    }
  }

  protected async load(page: number): Promise<void> {
    const version = ++this.requestVersion;
    this.loading.set(true);
    this.error.set('');
    this.failedPage.set(null);
    try {
      const result = await api.listManagedScoutMessages(page);
      if (version === this.requestVersion) {
        this.page.set(result);
        this.selectedIds.set([]);
      }
    } catch (error) {
      if (version === this.requestVersion) {
        this.page.set(null);
        this.selectedIds.set([]);
        this.failedPage.set(page);
        this.error.set(this.errorMessage(error));
      }
    } finally {
      if (version === this.requestVersion) this.loading.set(false);
    }
  }

  protected pageCount(): number { return Math.max(1, Math.ceil((this.page()?.totalCount ?? 0) / 15)); }
  protected changePage(page: number): void { if (page >= 1 && page <= this.pageCount()) void this.load(page); }
  protected allSelected(): boolean {
    const items = this.page()?.items ?? [];
    return items.length > 0 && items.every(item => this.selectedIds().includes(item.id));
  }
  protected toggle(id: string, event: Event): void {
    const checked = (event.target as HTMLInputElement).checked;
    this.selectedIds.update(ids => checked ? [...ids.filter(item => item !== id), id] : ids.filter(item => item !== id));
  }
  protected togglePage(event: Event): void {
    this.selectedIds.set((event.target as HTMLInputElement).checked ? (this.page()?.items ?? []).map(item => item.id) : []);
  }
  protected openAdd(): void {
    this.heading = '';
    this.body = '';
    this.author = this.username;
    this.expiration = '';
    this.error.set('');
    this.success.set('');
    this.adding.set(true);
  }
  protected cancelAdd(): void { this.adding.set(false); this.error.set(''); }
  protected async save(): Promise<void> {
    if (!this.heading.trim() || !this.body.trim() || !this.author.trim()) {
      this.error.set('Heading, body and author are required.');
      return;
    }
    this.saving.set(true);
    this.error.set('');
    try {
      await api.addScoutMessage({ heading: this.heading.trim(), body: this.body, author: this.author.trim(), expirationLocal: this.expiration || null });
      this.adding.set(false);
      await this.load(1);
      this.success.set('Message added successfully.');
    } catch (error) {
      this.error.set(this.errorMessage(error));
    } finally {
      this.saving.set(false);
    }
  }
  protected async deleteSelected(): Promise<void> {
    const ids = this.selectedIds();
    if (!ids.length || !window.confirm(`Soft-delete ${ids.length} selected message${ids.length === 1 ? '' : 's'}?`)) return;
    this.deleting.set(true);
    this.error.set('');
    this.success.set('');
    try {
      await api.deleteScoutMessages(ids);
      const current = this.page();
      const remaining = Math.max(0, (current?.totalCount ?? 0) - ids.length);
      const newPage = Math.min(current?.page ?? 1, Math.max(1, Math.ceil(remaining / 15)));
      await this.load(newPage);
      this.success.set('Selected messages deleted.');
    } catch (error) {
      this.error.set(this.errorMessage(error));
    } finally {
      this.deleting.set(false);
    }
  }
  private errorMessage(error: unknown): string {
    return error instanceof Error ? error.message : 'The request failed. Please try again.';
  }
}
