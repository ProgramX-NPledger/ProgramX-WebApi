import { signal } from '@angular/core';

const messages = [
  'Please stand by, just warming up the servers ...',
  "It's slower than we'd like, but we're getting there ...",
  'Fast servers are expensive, and so are rubber bands, apparently ...',
  'Finding how deep the rabbit-hole goes ...'
];
const lastMessageKey = 'programx.lastSlowLoadingMessage';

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
        let previous = this.message();
        if (!previous) {
          try {
            previous = window.localStorage.getItem(lastMessageKey) ?? '';
          } catch (error) {
            console.warn('Could not read the previous slow-loading message.', error);
          }
        }
        const choices = messages.filter(message => message !== previous);
        const selected = choices[Math.floor(Math.random() * choices.length)];
        this.message.set(selected);
        try {
          window.localStorage.setItem(lastMessageKey, selected);
        } catch (error) {
          console.warn('Could not save the slow-loading message.', error);
        }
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
