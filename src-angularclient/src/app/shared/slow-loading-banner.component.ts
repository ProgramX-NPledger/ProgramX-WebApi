import { Component } from '@angular/core';
import { communicationStatus } from '../core/communication-status';

@Component({
  selector: 'app-slow-loading-banner',
  template: `
    <div class="slow-banner" [class.slow-banner-visible]="status.visible()"
      role="status" aria-live="polite" [attr.aria-hidden]="!status.visible()">
      <div class="slow-banner-content"><p>{{ status.message() }}</p></div>
    </div>
  `,
  styles: `
    :host { display: contents; }
    .slow-banner {
      position: sticky;
      top: 0;
      z-index: 50;
      display: grid;
      grid-template-rows: 0fr;
      overflow: hidden;
      color: #fff;
      background: #b91c1c;
      opacity: 0;
      transition: grid-template-rows 250ms ease, opacity 250ms ease;
    }
    .slow-banner-visible { grid-template-rows: 1fr; opacity: 1; }
    .slow-banner-content { min-height: 0; overflow: hidden; }
    p { margin: 0; padding: 12px 16px; text-align: center; }
    @media (prefers-reduced-motion: reduce) {
      .slow-banner { transition: none; }
    }
  `
})
export class SlowLoadingBannerComponent {
  protected readonly status = communicationStatus;
}
