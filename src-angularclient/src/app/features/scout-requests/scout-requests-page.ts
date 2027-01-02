import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { api } from '../../core/api';
import type {
  ScoutRequestPage,
  ScoutRequestSortBy,
  ScoutRequestSummary,
  ScoutScoreTerm
} from '../../core/api-contract';

const day = 86400000;
const typeColors = ['#ea580c', '#2563eb', '#16a34a', '#7c3aed', '#db2777', '#0891b2', '#ca8a04', '#64748b'];

interface SourceBar {
  label: string;
  total: number;
  x: number;
  top: number;
  segments: { type: string; count: number; y: number; height: number; color: string }[];
}

@Component({
  selector: 'app-scout-requests-page',
  imports: [FormsModule],
  template: `
    <div class="page-content score-page requests-page">
      <header class="page-heading">
        <div>
          <p class="eyebrow eyebrow--plain">1st Marown Scouts</p>
          <h1>Scout requests</h1>
          <p>See how the Scouts pages are being visited and where visitors come from.</p>
        </div>
        @if (terms().length > 0) {
          <label class="term-select">
            <span>Term</span>
            <select class="select select-bordered" name="requestTerm" [ngModel]="selectedTermId()" (ngModelChange)="selectTerm($event)">
              @for (term of terms(); track term.id) {
                <option [value]="term.id">{{ term.name }}{{ term.isCurrent ? ' · Current' : '' }}</option>
              }
            </select>
          </label>
        }
      </header>

      @if (loading()) {
        <div class="empty-state" role="status">Loading Scout requests…</div>
      } @else if (error()) {
        <div class="alert alert-error" role="alert">{{ error() }}</div>
        <button class="btn btn-outline btn-sm" type="button" (click)="load()">Try again</button>
      } @else if (summary(); as data) {
        <section class="score-panel" aria-labelledby="requests-chart-heading">
          <h2 id="requests-chart-heading" class="panel-title">Requests</h2>
          <p class="muted">Page visits and Parent Portal visits per day.</p>
          <div class="chart-shell">
            <svg class="score-chart" [attr.viewBox]="'0 0 ' + lineWidth(data) + ' 320'" [style.min-width.px]="lineWidth(data)" role="img" aria-label="Daily visits and Parent Portal visits over the term">
              <line x1="54" y1="20" x2="54" y2="276" class="chart-axis"></line>
              <line x1="54" y1="276" [attr.x2]="lineWidth(data) - 22" y2="276" class="chart-axis"></line>
              <line x1="54" y1="20" [attr.x2]="lineWidth(data) - 22" y2="20" class="chart-grid"></line>
              <text x="14" y="25" class="chart-label">{{ dailyMaximum(data) }}</text>
              <text x="24" y="281" class="chart-label">0</text>
              @for (tick of weekTicks(data); track tick.date) {
                <line [attr.x1]="tick.x" y1="276" [attr.x2]="tick.x" y2="282" class="chart-axis"></line>
                <text [attr.x]="tick.x" y="304" text-anchor="middle" class="chart-label">{{ formatDate(tick.date) }}</text>
              }
              <path class="visits-line" [attr.d]="linePath(data, 'visits')" fill="none" stroke="#ea580c" stroke-width="3" stroke-linejoin="round"></path>
              <path class="portal-line" [attr.d]="linePath(data, 'parentPortalVisits')" fill="none" stroke="#2563eb" stroke-width="2" stroke-linejoin="round"></path>
              @for (point of data.days; track point.date) {
                <circle [attr.cx]="lineX(data, point.date)" [attr.cy]="lineY(data, point.visits)" r="3" fill="#ea580c">
                  <title>{{ formatDate(point.date) }}: {{ point.visits }} visits, {{ point.parentPortalVisits }} Parent Portal</title>
                </circle>
              }
            </svg>
          </div>
          <div class="chart-legend">
            <span><i style="background: #ea580c"></i>Visits</span>
            <span><i style="background: #2563eb"></i>Parent Portal visits</span>
          </div>
        </section>

        <section class="score-panel" aria-labelledby="source-chart-heading">
          <h2 id="source-chart-heading" class="panel-title">Source</h2>
          <p class="muted">Visits by <code>src</code>, stacked by <code>typ</code>.</p>
          @if (bars().length > 0) {
            <div class="chart-shell">
              <svg class="score-chart source-chart" [attr.viewBox]="'0 0 ' + barWidth() + ' 320'" [style.min-width.px]="barWidth()" role="img" aria-label="Visits by source and type">
                <line x1="54" y1="276" [attr.x2]="barWidth() - 22" y2="276" class="chart-axis"></line>
                @for (bar of bars(); track bar.label) {
                  @for (segment of bar.segments; track segment.type) {
                    <rect [attr.x]="bar.x" [attr.y]="segment.y" width="56" [attr.height]="segment.height" [attr.fill]="segment.color">
                      <title>{{ bar.label }} · {{ segment.type }}: {{ segment.count }}</title>
                    </rect>
                  }
                  <text [attr.x]="bar.x + 28" [attr.y]="bar.top - 6" text-anchor="middle" class="chart-label">{{ bar.total }}</text>
                  <text [attr.x]="bar.x + 28" y="298" text-anchor="middle" class="chart-label">{{ bar.label }}</text>
                }
              </svg>
            </div>
            <div class="chart-legend" aria-label="Request types">
              @for (type of types(); track type; let index = $index) {
                <span><i [style.backgroundColor]="typeColor(index)"></i>{{ type }}</span>
              }
            </div>
          } @else {
            <div class="empty-state">No visits have been recorded for this term.</div>
          }
        </section>

        <section class="score-panel" aria-labelledby="requests-table-heading">
          <h2 id="requests-table-heading" class="panel-title">All requests</h2>
          <p class="muted">Visits and signed-in usernames are kept for 12 months. Browser details are removed after 3 days.</p>
          <div class="filter-grid" aria-label="Filter requests">
            <label><span>Date</span><input class="input input-bordered" type="date" name="filterDate" [(ngModel)]="filters.date" (ngModelChange)="applyFilters()"></label>
            <label><span>Page</span><input class="input input-bordered" name="filterPage" [(ngModel)]="filters.pagePath" (ngModelChange)="applyFilters()"></label>
            <label><span>Username</span><input class="input input-bordered" name="filterUsername" [(ngModel)]="filters.username" (ngModelChange)="applyFilters()"></label>
            <label><span>Source</span>
              <select class="select select-bordered" name="filterSource" [(ngModel)]="filters.source" (ngModelChange)="applyFilters()">
                <option value="">All sources</option>
                @for (source of sources(); track source) { <option [value]="source">{{ source }}</option> }
              </select>
            </label>
            <label><span>Type</span>
              <select class="select select-bordered" name="filterType" [(ngModel)]="filters.type" (ngModelChange)="applyFilters()">
                <option value="">All types</option>
                @for (type of types(); track type) { <option [value]="type">{{ type }}</option> }
              </select>
            </label>
            <label><span>Parent Portal</span>
              <select class="select select-bordered" name="filterPortal" [(ngModel)]="filters.parentPortal" (ngModelChange)="applyFilters()">
                <option value="">All</option><option value="true">Yes</option><option value="false">No</option>
              </select>
            </label>
            <label><span>Referrer</span><input class="input input-bordered" name="filterReferrer" [(ngModel)]="filters.referrer" (ngModelChange)="applyFilters()"></label>
            <label><span>Status</span><input class="input input-bordered" inputmode="numeric" name="filterStatus" [(ngModel)]="filters.statusCode" (ngModelChange)="applyFilters()"></label>
            <label><span>Min. duration (ms)</span><input class="input input-bordered" inputmode="numeric" name="filterDuration" [(ngModel)]="filters.minimumDurationMs" (ngModelChange)="applyFilters()"></label>
            <label><span>Browser</span><input class="input input-bordered" name="filterBrowser" [(ngModel)]="filters.browser" (ngModelChange)="applyFilters()"></label>
          </div>

          @if (tableError()) {
            <div class="alert alert-error" role="alert">{{ tableError() }}</div>
          }
          @if (requests(); as result) {
            <div class="table-toolbar"><p>{{ result.totalCount }} requests</p></div>
            @if (result.items.length > 0) {
              <div class="table-scroll">
                <table class="score-table" aria-label="All Scout requests">
                  <thead>
                    <tr>
                      @for (column of columns; track column.id) {
                        <th scope="col" [attr.aria-sort]="sortBy !== column.id ? null : sortDirection === 'asc' ? 'ascending' : 'descending'">
                          <button type="button" (click)="sort(column.id)">{{ column.label }}{{ sortMarker(column.id) }}</button>
                        </th>
                      }
                    </tr>
                  </thead>
                  <tbody>
                    @for (item of result.items; track item.id) {
                      <tr>
                        <td><time [attr.datetime]="item.recordedAt">{{ formatDateTime(item.recordedAt) }}</time></td>
                        <td>{{ item.page }}</td>
                        <td>{{ item.username ?? '—' }}</td>
                        <td>{{ item.source ?? '—' }}</td>
                        <td>{{ item.type ?? '—' }}</td>
                        <td>{{ item.parentPortal ? 'Yes' : 'No' }}</td>
                        <td>{{ item.referrer ?? '—' }}</td>
                        <td>{{ item.statusCode ?? '—' }}</td>
                        <td>{{ formatDuration(item.durationMs) }}</td>
                        <td class="browser-cell" [title]="item.browser">{{ item.browser || '—' }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            } @else {
              <div class="empty-state">No requests match these filters.</div>
            }
            <nav class="paginator" aria-label="Request pages">
              <span>Page {{ result.page }} of {{ pageCount() }}</span>
              <div>
                <button class="btn btn-outline btn-sm" type="button" [disabled]="result.page <= 1" (click)="changePage(1)">First</button>
                <button class="btn btn-outline btn-sm" type="button" [disabled]="result.page <= 1" (click)="changePage(result.page - 1)">Previous</button>
                <button class="btn btn-outline btn-sm" type="button" [disabled]="result.page >= pageCount()" (click)="changePage(result.page + 1)">Next</button>
                <button class="btn btn-outline btn-sm" type="button" [disabled]="result.page >= pageCount()" (click)="changePage(pageCount())">Last</button>
              </div>
            </nav>
          }
        </section>
      } @else {
        <div class="empty-state">There are no OSM terms available.</div>
      }
    </div>
  `
})
export class ScoutRequestsPageComponent implements OnInit {
  readonly terms = signal<ScoutScoreTerm[]>([]);
  readonly selectedTermId = signal('');
  readonly summary = signal<ScoutRequestSummary | null>(null);
  readonly requests = signal<ScoutRequestPage | null>(null);
  readonly bars = signal<SourceBar[]>([]);
  readonly sources = signal<string[]>([]);
  readonly types = signal<string[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly tableError = signal('');

  readonly columns: { id: ScoutRequestSortBy; label: string }[] = [
    { id: 'recordedAt', label: 'Time' },
    { id: 'page', label: 'Page' },
    { id: 'username', label: 'Username' },
    { id: 'source', label: 'Source' },
    { id: 'type', label: 'Type' },
    { id: 'parentPortal', label: 'Parent Portal' },
    { id: 'referrer', label: 'Referrer' },
    { id: 'statusCode', label: 'Status' },
    { id: 'durationMs', label: 'Duration' },
    { id: 'browser', label: 'Browser' }
  ];

  filters = this.emptyFilters();
  sortBy: ScoutRequestSortBy = 'recordedAt';
  sortDirection: 'asc' | 'desc' = 'desc';

  private summaryRequest = 0;
  private tableRequest = 0;

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  async load(): Promise<void> {
    const requestId = ++this.summaryRequest;
    this.loading.set(true);
    this.error.set('');
    try {
      if (this.terms().length === 0) this.terms.set(await api.listScoutScoreTerms());
      const terms = this.terms();
      const selected = terms.find(term => term.id === this.selectedTermId())
        ?? terms.find(term => term.isCurrent)
        ?? [...terms].sort((left, right) => right.startDate.localeCompare(left.startDate))[0];
      if (!selected) return;
      this.selectedTermId.set(selected.id);
      const [summary] = await Promise.all([api.getScoutRequestSummary(selected.id), this.loadRequests(1)]);
      if (requestId !== this.summaryRequest) return;
      this.buildSources(summary);
      this.summary.set(summary);
    } catch (error) {
      if (requestId === this.summaryRequest) this.error.set(this.errorMessage(error));
    } finally {
      if (requestId === this.summaryRequest) this.loading.set(false);
    }
  }

  async selectTerm(termId: string): Promise<void> {
    this.selectedTermId.set(termId);
    this.filters = this.emptyFilters();
    this.summary.set(null);
    this.requests.set(null);
    await this.load();
  }

  async loadRequests(page: number): Promise<void> {
    const requestId = ++this.tableRequest;
    this.tableError.set('');
    // Non-numeric text would be rejected by the API.
    const digits = (value: string) => value.replace(/\D/g, '').slice(0, 8);
    try {
      const result = await api.listScoutRequests({
        ...this.filters,
        statusCode: digits(this.filters.statusCode),
        minimumDurationMs: digits(this.filters.minimumDurationMs),
        termId: this.selectedTermId(),
        page,
        sortBy: this.sortBy,
        sortDirection: this.sortDirection
      });
      if (requestId === this.tableRequest) this.requests.set(result);
    } catch (error) {
      if (requestId === this.tableRequest) this.tableError.set(this.errorMessage(error));
    }
  }

  applyFilters(): void {
    void this.loadRequests(1);
  }

  sort(column: ScoutRequestSortBy): void {
    this.sortDirection = this.sortBy === column && this.sortDirection === 'asc' ? 'desc' : 'asc';
    this.sortBy = column;
    void this.loadRequests(1);
  }

  sortMarker(column: ScoutRequestSortBy): string {
    return this.sortBy !== column ? '' : this.sortDirection === 'asc' ? ' ↑' : ' ↓';
  }

  changePage(page: number): void {
    void this.loadRequests(page);
  }

  pageCount(): number {
    const result = this.requests();
    return result ? Math.max(1, Math.ceil(result.totalCount / result.pageSize)) : 1;
  }

  lineWidth(summary: ScoutRequestSummary): number {
    const weeks = Math.ceil((Date.parse(summary.endDate) - Date.parse(summary.startDate)) / day / 7);
    return Math.max(900, 76 + weeks * 90);
  }

  lineX(summary: ScoutRequestSummary, date: string): number {
    const start = Date.parse(summary.startDate);
    const span = Math.max(day, Date.parse(summary.endDate) - start);
    return 54 + (Date.parse(date) - start) / span * (this.lineWidth(summary) - 98);
  }

  lineY(summary: ScoutRequestSummary, value: number): number {
    return 276 - value / this.dailyMaximum(summary) * 256;
  }

  dailyMaximum(summary: ScoutRequestSummary): number {
    return Math.max(1, ...summary.days.flatMap(point => [point.visits, point.parentPortalVisits]));
  }

  linePath(summary: ScoutRequestSummary, series: 'visits' | 'parentPortalVisits'): string {
    return summary.days
      .map((point, index) => `${index ? 'L' : 'M'}${this.lineX(summary, point.date).toFixed(1)} ${this.lineY(summary, point[series]).toFixed(1)}`)
      .join(' ');
  }

  weekTicks(summary: ScoutRequestSummary): { date: string; x: number }[] {
    const ticks: { date: string; x: number }[] = [];
    for (let time = Date.parse(summary.startDate); time <= Date.parse(summary.endDate); time += 7 * day) {
      const date = new Date(time).toISOString();
      ticks.push({ date, x: this.lineX(summary, date) });
    }
    return ticks;
  }

  barWidth(): number {
    return Math.max(900, 76 + this.bars().length * 110);
  }

  typeColor(index: number): string {
    return typeColors[index % typeColors.length];
  }

  formatDuration(value: number | null): string {
    return value === null ? '—' : `${Math.round(value)} ms`;
  }

  formatDate(value: string): string {
    return new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', timeZone: 'UTC' }).format(new Date(value));
  }

  formatDateTime(value: string): string {
    return new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeStyle: 'medium', timeZone: 'Europe/London' }).format(new Date(value));
  }

  private buildSources(summary: ScoutRequestSummary): void {
    const label = (value: string | null) => value ?? '(none)';
    const sources = [...new Set(summary.sources.map(item => label(item.source)))];
    const types = [...new Set(summary.sources.map(item => label(item.type)))].sort();
    const totals = sources.map(source => summary.sources
      .filter(item => label(item.source) === source)
      .reduce((total, item) => total + item.count, 0));
    const maximum = Math.max(1, ...totals);
    this.sources.set(sources);
    this.types.set(types);
    this.bars.set(sources.map((source, index) => {
      let top = 276;
      const segments = summary.sources.filter(item => label(item.source) === source).map(item => {
        const height = item.count / maximum * 240;
        top -= height;
        const type = label(item.type);
        return { type, count: item.count, y: top, height, color: this.typeColor(types.indexOf(type)) };
      });
      return { label: source, total: totals[index], x: 80 + index * 110, top, segments };
    }));
  }

  private emptyFilters() {
    return {
      date: '', pagePath: '', username: '', source: '', type: '', parentPortal: '',
      referrer: '', statusCode: '', minimumDurationMs: '', browser: ''
    };
  }

  private errorMessage(error: unknown): string {
    return error instanceof Error ? error.message : 'The request could not be completed.';
  }
}
