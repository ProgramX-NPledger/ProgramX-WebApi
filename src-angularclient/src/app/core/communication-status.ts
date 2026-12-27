import { signal } from '@angular/core';

const messages = [
  'Please stand by, just warming up the servers ...',
  "It's slower than we'd like, but we're getting there ...",
  'Fast servers are expensive, and so are rubber bands, apparently ...'
];

export class CommunicationStatus {
  readonly visible = signal(false);
  readonly message = signal('');
  private active = 0;
  private showTimer: ReturnType<typeof setTimeout> | undefined;
  private idleTimer: ReturnType<typeof setTimeout> | undefined;

  start(): () => void {
    if (this.idleTimer !== undefined) {
      clearTimeout(this.idleTimer);
      this.idleTimer = undefined;
    } else if (this.active === 0) {
      this.showTimer = setTimeout(() => {
        this.showTimer = undefined;
        this.message.set(messages[Math.floor(Math.random() * messages.length)]);
        this.visible.set(true);
      }, 5000);
    }

    this.active++;
    let stopped = false;
    return () => {
      if (stopped) return;
      stopped = true;
      this.active--;
      if (this.active !== 0) return;

      // Allow promise continuations to start the next request in the same loading sequence.
      this.idleTimer = setTimeout(() => {
        this.idleTimer = undefined;
        if (this.showTimer !== undefined) clearTimeout(this.showTimer);
        this.showTimer = undefined;
        this.visible.set(false);
      }, 0);
    };
  }
}

export const communicationStatus = new CommunicationStatus();
