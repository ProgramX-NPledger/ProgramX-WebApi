import { DatePipe } from '@angular/common';
import { Component, OnDestroy, OnInit, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LucideExternalLink, LucideFile, LucideFileImage, LucideFileText } from '@lucide/angular';
import { api } from '../../core/api';
import type { ScoutsActivity, ScoutsAttachment, ScoutsFeedItem } from '../../core/api-contract';
import { scoutsServiceId, scoutsThemeColour } from '../../core/scouts-session';
import { RetryCountdown } from './retry-countdown';
import {
  LoadState,
  bannerSentences,
  describeError,
  formatSize,
  isDeadlineSoon,
  parentPortalUrl,
  safeColour,
  scoutsNewsUrl
} from './scouts-shared';

interface FileEntry {
  activity: ScoutsActivity;
  attachment: ScoutsAttachment;
}

const idle = <T>(): LoadState<T> => ({ loading: true, data: null, error: '', retryAfterSeconds: null });

@Component({
  selector: 'app-scouts-dashboard',
  imports: [DatePipe, RouterLink, LucideExternalLink, LucideFile, LucideFileImage, LucideFileText],
  templateUrl: './scouts-dashboard.html',
  styleUrl: './scouts-dashboard.css'
})
export class ScoutsDashboardComponent implements OnInit, OnDestroy {
  protected readonly serviceId = scoutsServiceId;
  protected readonly themeColour = scoutsThemeColour;
  protected readonly portalUrl = parentPortalUrl;
  protected readonly newsUrl = scoutsNewsUrl;
  protected readonly sentence = bannerSentences[Math.floor(Math.random() * bannerSentences.length)];
  protected readonly activities = signal<LoadState<ScoutsActivity[]>>(idle());
  protected readonly feeds = signal<LoadState<{ items: ScoutsFeedItem[]; unavailable: string[] }>>(idle());
  protected readonly activitiesWait = new RetryCountdown();
  protected readonly feedsWait = new RetryCountdown();
  protected readonly files = computed<FileEntry[]>(() =>
    (this.activities().data ?? []).flatMap((activity) => activity.attachments.map((attachment) => ({ activity, attachment })))
  );

  ngOnInit(): void {
    void this.loadActivities();
    void this.loadFeeds();
  }

  ngOnDestroy(): void {
    this.activitiesWait.stop();
    this.feedsWait.stop();
  }

  protected async loadActivities(): Promise<void> {
    this.activities.set(idle());
    try {
      const page = await api.getScoutsActivities();
      this.activities.set({ loading: false, data: page.items, error: '', retryAfterSeconds: null });
    } catch (error) {
      const { message, retryAfterSeconds } = describeError(error);
      this.activities.set({ loading: false, data: null, error: message, retryAfterSeconds });
      this.activitiesWait.start(retryAfterSeconds);
    }
  }

  protected async loadFeeds(): Promise<void> {
    this.feeds.set(idle());
    try {
      const result = await api.getScoutsFeeds();
      this.feeds.set({
        loading: false,
        data: { items: result.items, unavailable: result.unavailableSources },
        error: '',
        retryAfterSeconds: null
      });
    } catch (error) {
      const { message, retryAfterSeconds } = describeError(error);
      this.feeds.set({ loading: false, data: null, error: message, retryAfterSeconds });
      this.feedsWait.start(retryAfterSeconds);
    }
  }

  protected cardColour(activity: ScoutsActivity): string {
    return safeColour(activity.backgroundColor, '#ffffff');
  }

  protected deadlineSoon(activity: ScoutsActivity): boolean {
    return isDeadlineSoon(activity.confirmationDeadline);
  }

  protected size(bytes: number): string {
    return formatSize(bytes);
  }

  protected downloadUrl(entry: FileEntry): string {
    return api.scoutsAttachmentUrl(entry.activity.type, entry.activity.id, entry.attachment.id);
  }

  protected fileKind(attachment: ScoutsAttachment): 'image' | 'text' | 'other' {
    if (attachment.contentType.startsWith('image/')) {
      return 'image';
    }
    return attachment.contentType === 'application/pdf' || attachment.contentType.startsWith('text/') ? 'text' : 'other';
  }

  protected pillColour(item: ScoutsFeedItem): string {
    return safeColour(item.pillColour, '#4d2177');
  }

  protected safeExternal(url: string): string {
    return /^https:\/\//i.test(url) ? url : '#';
  }
}
