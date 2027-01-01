import { AfterViewInit, Component, computed, DestroyRef, ElementRef, inject, input, OnInit, signal } from '@angular/core';
import { api } from '../../core/api';
import type { ScoutScoreTerm } from '../../core/api-contract';
import { ScoutsLoadingComponent } from './scouts-loading.component';

const dayMs = 86_400_000;
const weekMs = 7 * dayMs;
const dateFormat = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' });

@Component({
  selector: 'app-term-roadmap',
  imports: [ScoutsLoadingComponent],
  template: `
    <section class="roadmap-card" [class.event]="activityType() === 'event'" aria-label="Activity term roadmap">
      @if (state() === 'loading') {
        <div class="roadmap-body">
          <app-scouts-loading size="sm" label="Loading term roadmap" />
        </div>
      } @else if (state() === 'error') {
        <div class="roadmap-body">
          <p role="alert">Term information is unavailable.</p>
          <button class="btn btn-sm" type="button" (click)="load()">Try again</button>
        </div>
      } @else if (term(); as selectedTerm) {
        <h2>{{ selectedTerm.name }}</h2>
        <div class="roadmap-body">
          <div class="map">
            <svg class="route-map" [attr.width]="mapWidth()" [attr.height]="mapHeight()" [attr.viewBox]="'0 0 ' + mapWidth() + ' ' + mapHeight()" aria-hidden="true">
              <path class="route-line" [attr.d]="routePath()"></path>
              @for (station of stations(); track station.start) {
                <circle class="station-dot" [attr.cx]="station.x" [attr.cy]="station.y" r="7"></circle>
                @if (station.start < activityWeek()) {
                  <circle class="previous-week-dot" [attr.cx]="station.x" [attr.cy]="station.y" r="2.5"></circle>
                }
                <text class="station-label" [attr.x]="columns() === 1 ? station.x + 20 : station.x"
                  [attr.y]="columns() === 1 ? station.y - 5 : station.y + 25" [attr.text-anchor]="columns() === 1 ? 'start' : 'middle'">
                  <tspan [attr.x]="columns() === 1 ? station.x + 20 : station.x">Week of</tspan>
                  <tspan [attr.x]="columns() === 1 ? station.x + 20 : station.x" dy="16">{{ station.label }}</tspan>
                </text>
                @if (todayPosition() === station.start) {
                  <text class="today-label" [attr.x]="columns() === 1 ? station.x + 20 : station.x"
                    [attr.y]="columns() === 1 ? station.y + 33 : station.y - 34"
                    [attr.text-anchor]="columns() === 1 ? 'start' : 'middle'"
                    [attr.textLength]="columns() === 1 && mapWidth() < 185 ? (mapWidth() > 49 ? mapWidth() - 48 : 1) : null"
                    lengthAdjust="spacingAndGlyphs">Today: {{ todayLabel }}</text>
                  <path class="today-arrow" [attr.d]="columns() === 1
                    ? 'M ' + (station.x + 14) + ' ' + (station.y + 24) + ' v 10 l -8 -5 z'
                    : 'M ' + (station.x - 6) + ' ' + (station.y - 23) + ' h 12 l -6 9 z'"></path>
                }
                @if (activityWeek() === station.start) {
                  <path class="activity-arrow" [attr.d]="columns() === 1
                    ? 'M ' + (station.x + 14) + ' ' + (station.y + 42) + ' v 10 l -8 -5 z'
                    : 'M ' + (station.x - 6) + ' ' + (station.y + 59) + ' h 12 l -6 -9 z'"></path>
                  <text class="activity-label" [attr.x]="columns() === 1 ? station.x + 20 : station.x"
                    [attr.y]="columns() === 1 ? station.y + 51 : station.y + 77"
                    [attr.text-anchor]="columns() === 1 ? 'start' : 'middle'"
                    [attr.textLength]="columns() === 1 && mapWidth() < 185 ? (mapWidth() > 49 ? mapWidth() - 48 : 1) : null"
                    lengthAdjust="spacingAndGlyphs">Activity: {{ activityLabel() }}</text>
                }
              }
            </svg>
          </div>
          <ol class="roadmap-accessible" [attr.aria-label]="'Weeks in ' + selectedTerm.name">
            @for (week of weeks(); track week.start) {
              <li>Week of <time [attr.datetime]="week.start">{{ week.label }}</time>
                @if (week.start < activityWeek()) { <span> · Before activity</span> }
                @if (todayPosition() === week.start) { <span> · Today: {{ todayLabel }}</span> }
                @if (activityWeek() === week.start) { <span> · Activity: {{ activityLabel() }}</span> }
              </li>
            }
          </ol>
        </div>
      } @else {
        <div class="roadmap-body">
          <p role="status">No term was found for this activity.</p>
        </div>
      }
    </section>
  `,
  styles: [`
    .roadmap-card { --route-colour:var(--scouts-meeting-colour); overflow:hidden; border:1px solid #d8dee9; border-radius:10px; background:#fff; color:#172033; }
    .roadmap-card.event { --route-colour:var(--scouts-event-colour); }
    h2 { margin:0; padding:16px 16px 0; font-size:17px; }
    .roadmap-body { padding:12px 16px; }
    p { margin:0 0 8px; }
    .route-map { display:block; width:100%; height:auto; }
    .route-line { fill:none; stroke:var(--route-colour); stroke-width:7; stroke-linecap:round; stroke-linejoin:round; }
    .station-dot { fill:#fff; stroke:var(--route-colour); stroke-width:3; }
    .previous-week-dot { fill:var(--route-colour); }
    .station-label { fill:#172033; font-size:12px; }
    .today-label, .activity-label { fill:#172033; font-size:12px; font-weight:700; }
    .today-arrow, .activity-arrow { fill:var(--route-colour); }
    .roadmap-accessible { position:absolute; width:1px; height:1px; padding:0; margin:-1px; overflow:hidden; clip:rect(0,0,0,0); white-space:nowrap; border:0; }
  `]
})
export class TermRoadmapComponent implements OnInit, AfterViewInit {
  readonly activityDate = input.required<string>();
  readonly activityType = input.required<'meeting' | 'event'>();
  protected readonly state = signal<'loading' | 'error' | 'data'>('loading');
  private readonly terms = signal<ScoutScoreTerm[]>([]);
  private readonly destroyRef = inject(DestroyRef);
  private readonly element = inject(ElementRef<HTMLElement>);
  protected readonly mapWidth = signal(600);
  private readonly today = this.localToday();
  protected readonly todayWeek = new Date(this.weekStart(this.today)).toISOString().slice(0, 10);
  protected readonly todayLabel = dateFormat.format(new Date(`${this.today}T00:00:00Z`));
  protected readonly activityLabel = computed(() => dateFormat.format(new Date(`${this.activityDate()}T00:00:00Z`)));
  protected readonly activityWeek = computed(() => new Date(this.weekStart(this.activityDate())).toISOString().slice(0, 10));
  protected readonly term = computed(() => this.terms().find(term =>
    term.startDate <= this.activityDate() && this.activityDate() <= term.endDate) ?? null);
  protected readonly weeks = computed(() => {
    const term = this.term();
    if (!term) return [];
    const start = this.weekStart(term.startDate);
    const end = this.weekStart(term.endDate);
    const weeks: { start: string; label: string }[] = [];
    for (let date = start; date <= end; date += weekMs) {
      weeks.push({ start: new Date(date).toISOString().slice(0, 10), label: dateFormat.format(new Date(date)) });
    }
    return weeks;
  });
  protected readonly columns = computed(() => Math.max(1, Math.floor(this.mapWidth() / 150)));
  protected readonly stations = computed(() => this.weeks().map((week, index) => {
    const row = Math.floor(index / this.columns());
    const position = index % this.columns();
    const column = row % 2 === 0 ? position : this.columns() - 1 - position;
    return { ...week, row, x: this.columns() === 1 ? 28 : (column + 0.5) * this.mapWidth() / this.columns(), y: 60 + row * 150 };
  }));
  protected readonly mapHeight = computed(() => {
    const rows = Math.ceil(this.stations().length / this.columns());
    return Math.max(160, (rows - 1) * 150 + 160);
  });
  protected readonly routePath = computed(() => {
    const stations = this.stations();
    if (!stations.length) return '';
    const first = stations[0];
    const cap = this.columns() === 1 ? 0 : 25;
    let path = `M ${first.x - cap} ${first.y} L ${first.x} ${first.y}`;
    for (let index = 1; index < stations.length; index++) {
      const previous = stations[index - 1];
      const station = stations[index];
      if (previous.row !== station.row && this.columns() > 1) {
        const direction = previous.row % 2 === 0 ? 1 : -1;
        path += ` L ${previous.x + direction * 25} ${previous.y}`;
        path += ` L ${previous.x + direction * 50} ${previous.y + 25}`;
        path += ` L ${station.x + direction * 50} ${station.y - 25}`;
        path += ` L ${station.x + direction * 25} ${station.y}`;
      }
      path += ` L ${station.x} ${station.y}`;
    }
    const last = stations[stations.length - 1];
    const direction = last.row % 2 === 0 ? 1 : -1;
    return `${path} L ${last.x + direction * cap} ${last.y}`;
  });
  protected readonly todayPosition = computed(() => {
    return this.weeks().some(item => item.start === this.todayWeek) ? this.todayWeek : null;
  });

  ngOnInit(): void {
    void this.load();
  }

  ngAfterViewInit(): void {
    const updateWidth = (width: number) => {
      if (width > 34) this.mapWidth.set(width - 34);
    };
    updateWidth(this.element.nativeElement.getBoundingClientRect().width);
    if (typeof ResizeObserver !== 'undefined') {
      const observer = new ResizeObserver(entries => updateWidth(entries[0].contentRect.width));
      observer.observe(this.element.nativeElement);
      this.destroyRef.onDestroy(() => observer.disconnect());
    } else {
      const resize = () => updateWidth(this.element.nativeElement.getBoundingClientRect().width);
      window.addEventListener('resize', resize);
      this.destroyRef.onDestroy(() => window.removeEventListener('resize', resize));
    }
  }

  protected async load(): Promise<void> {
    this.state.set('loading');
    try {
      const terms = await api.listScoutScoreTerms();
      if (this.destroyRef.destroyed) return;
      this.terms.set(terms.map(term => ({
        ...term, startDate: term.startDate.slice(0, 10), endDate: term.endDate.slice(0, 10)
      })));
      this.state.set('data');
    } catch {
      if (!this.destroyRef.destroyed) this.state.set('error');
    }
  }

  private weekStart(value: string): number {
    const date = Date.parse(`${value}T00:00:00Z`);
    return date - ((new Date(date).getUTCDay() + 6) % 7) * dayMs;
  }

  private localToday(): string {
    const parts = new Intl.DateTimeFormat('en-GB', {
      timeZone: 'Europe/Isle_of_Man', year: 'numeric', month: '2-digit', day: '2-digit'
    }).formatToParts(new Date());
    const value = (type: Intl.DateTimeFormatPartTypes) => parts.find(part => part.type === type)!.value;
    return `${value('year')}-${value('month')}-${value('day')}`;
  }
}
