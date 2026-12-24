import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-upcoming-activity-detail',
  imports: [RouterLink],
  template: `
    <section class="detail-placeholder">
      <a [routerLink]="['/']" [queryParams]="{ service: '1stmarown-scouts' }">← Back to programme</a>
      <h1>Activity details</h1>
      <p>More details will be available here soon.</p>
      <a href="https://www.onlinescoutmanager.co.uk/" target="_blank" rel="noreferrer">Open Parent Portal</a>
    </section>
  `,
  styles: [`
    .detail-placeholder { max-width:900px; margin:0 auto; padding:24px; border:1px solid #d8dee9; border-radius:10px; background:#fff; color:#172033; }
    .detail-placeholder a { color:#315ca8; text-decoration:underline; }
    .detail-placeholder h1 { margin:20px 0 8px; }
    .detail-placeholder p { margin:0 0 16px; }
  `]
})
export class UpcomingActivityDetailComponent {}
