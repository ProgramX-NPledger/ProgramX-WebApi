import { Component, computed, input } from '@angular/core';
import { LucideCircleCheck, LucideCircleHelp, LucideCircleX, LucideClock } from '@lucide/angular';

@Component({
  selector: 'app-status-indicator',
  imports: [LucideCircleCheck, LucideCircleHelp, LucideCircleX, LucideClock],
  template: `
    <span class="status-value" [class]="'px-status--' + kind()">
      @switch (kind()) {
        @case ('success') { <svg lucideCircleCheck [size]="16" aria-hidden="true"></svg> }
        @case ('error') { <svg lucideCircleX [size]="16" aria-hidden="true"></svg> }
        @case ('pending') { <svg lucideClock [size]="16" aria-hidden="true"></svg> }
        @default { <svg lucideCircleHelp [size]="16" aria-hidden="true"></svg> }
      }
      <span>{{ label() ?? status() }}</span>
    </span>
  `,
  styles: [`
    .status-value { display:inline-flex; align-items:center; gap:5px; font-weight:600; vertical-align:middle; }
    .status-value svg { flex:none; }
    .px-status--success { color:#166534; }
    .px-status--error { color:#b91c1c; }
    .px-status--pending { color:#854d0e; }
    .px-status--unknown { color:#475569; }
    :host-context([data-theme="dark"]) .px-status--success { color:#86efac; }
    :host-context([data-theme="dark"]) .px-status--error { color:#fca5a5; }
    :host-context([data-theme="dark"]) .px-status--pending { color:#fde68a; }
    :host-context([data-theme="dark"]) .px-status--unknown { color:#cbd5e1; }
  `]
})
export class StatusIndicatorComponent {
  readonly status = input.required<string>();
  readonly label = input<string>();
  protected readonly kind = computed(() => {
    const status = this.status().trim().toLowerCase().replace(/[_-]/g, ' ');
    if (['healthy', 'reachable', 'success'].includes(status)) return 'success';
    if (['unhealthy', 'failure', 'failed', 'timed out', 'startup failure'].includes(status)) return 'error';
    if (['checking', 'queued', 'in progress', 'pending', 'requested', 'waiting', 'action required'].includes(status)) return 'pending';
    return 'unknown';
  });
}
