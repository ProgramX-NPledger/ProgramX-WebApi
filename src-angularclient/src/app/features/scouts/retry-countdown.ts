import { signal } from '@angular/core';

/** Counts down a Retry-After period so the retry control stays disabled until it elapses. */
export class RetryCountdown {
  readonly remaining = signal(0);
  private timer: ReturnType<typeof setInterval> | null = null;

  start(seconds: number | null): void {
    this.stop();
    if (!seconds || seconds <= 0) {
      return;
    }
    this.remaining.set(seconds);
    this.timer = setInterval(() => {
      this.remaining.update((value) => Math.max(0, value - 1));
      if (this.remaining() === 0) {
        this.stop();
      }
    }, 1000);
  }

  stop(): void {
    if (this.timer !== null) {
      clearInterval(this.timer);
      this.timer = null;
    }
    this.remaining.set(0);
  }
}
