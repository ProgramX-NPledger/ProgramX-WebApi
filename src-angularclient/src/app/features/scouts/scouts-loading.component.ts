import { Component, input } from '@angular/core';

export const SCOUTS_LOADING_MESSAGES: readonly string[] = [
  'Communicating with Online Scout Manager (OSM)',
  'Getting the stuff',
  'Making a list and checking it twice',
  'Asking politely',
  'Wrangling Parent Portal',
  'Tying knots in the data',
  "Checking the patrol's kit list",
  'Pitching the tent',
  'Asking Akela nicely',
  'Lighting the campfire (patiently)'
];

export function pickLoadingMessage(random: () => number = Math.random): string {
  const index = Math.min(Math.floor(random() * SCOUTS_LOADING_MESSAGES.length), SCOUTS_LOADING_MESSAGES.length - 1);
  return SCOUTS_LOADING_MESSAGES[index];
}

@Component({
  selector: 'app-scouts-loading',
  template: `<span class="loading loading-spinner" [class.loading-sm]="size() === 'sm'" [class.loading-md]="size() === 'md'" [class.loading-lg]="size() === 'lg'" aria-hidden="true"></span><span>{{ message }}…</span>`,
  host: { role: 'status', '[attr.aria-label]': 'label()', style: 'display:inline-flex;align-items:center;gap:8px' }
})
export class ScoutsLoadingComponent {
  readonly size = input<'sm' | 'md' | 'lg'>('md');
  readonly label = input('Loading');
  protected readonly message = pickLoadingMessage();
}
