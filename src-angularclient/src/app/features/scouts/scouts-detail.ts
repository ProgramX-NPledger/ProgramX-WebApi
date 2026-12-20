import { DatePipe } from '@angular/common';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import QRCode from 'qrcode';
import { api } from '../../core/api';
import type { ScoutsActivity, ScoutsActivityType } from '../../core/api-contract';
import { scoutsPermalink, scoutsThemeColour } from '../../core/scouts-session';
import { RetryCountdown } from './retry-countdown';
import { LoadState, describeError, formatSize, parentPortalUrl, safeColour, scoutsNewsUrl } from './scouts-shared';

@Component({
  selector: 'app-scouts-detail',
  imports: [DatePipe, RouterLink],
  templateUrl: './scouts-detail.html'
})
export class ScoutsDetailComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  protected readonly portalUrl = parentPortalUrl;
  protected readonly newsUrl = scoutsNewsUrl;
  protected readonly themeColour = scoutsThemeColour;
  protected readonly state = signal<LoadState<ScoutsActivity>>({ loading: true, data: null, error: '', retryAfterSeconds: null });
  protected readonly notFound = signal(false);
  protected readonly permalink = signal('');
  protected readonly qrCode = signal('');
  protected readonly wait = new RetryCountdown();

  ngOnInit(): void {
    void this.load();
  }

  ngOnDestroy(): void {
    this.wait.stop();
  }

  protected async load(): Promise<void> {
    const type = this.route.snapshot.paramMap.get('type');
    const id = this.route.snapshot.paramMap.get('id');
    this.notFound.set(false);
    if ((type !== 'meeting' && type !== 'event') || !id) {
      this.state.set({ loading: false, data: null, error: '', retryAfterSeconds: null });
      this.notFound.set(true);
      return;
    }
    this.state.set({ loading: true, data: null, error: '', retryAfterSeconds: null });
    try {
      const activity = await api.getScoutsActivity(type as ScoutsActivityType, id);
      this.state.set({ loading: false, data: activity, error: '', retryAfterSeconds: null });
      const link = scoutsPermalink(activity.type, activity.id);
      this.permalink.set(link);
      this.qrCode.set(await QRCode.toDataURL(link, { margin: 1, width: 192 }));
    } catch (error) {
      if (error instanceof Error && 'status' in error && error.status === 404) {
        this.state.set({ loading: false, data: null, error: '', retryAfterSeconds: null });
        this.notFound.set(true);
        return;
      }
      const { message, retryAfterSeconds } = describeError(error);
      this.state.set({ loading: false, data: null, error: message, retryAfterSeconds });
      this.wait.start(retryAfterSeconds);
    }
  }

  protected colour(activity: ScoutsActivity): string {
    return safeColour(activity.backgroundColor, '#ffffff');
  }

  protected size(bytes: number): string {
    return formatSize(bytes);
  }

  protected downloadUrl(activity: ScoutsActivity, attachmentId: string): string {
    return api.scoutsAttachmentUrl(activity.type, activity.id, attachmentId);
  }
}
