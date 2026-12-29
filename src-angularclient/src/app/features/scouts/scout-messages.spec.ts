import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { api } from '../../core/api';
import type { ScoutMessage } from '../../core/api-contract';
import { ScoutMessagesPanelComponent } from './scout-messages-panel.component';
import { ScoutMessagesPageComponent } from './scout-messages-page.component';

describe('Scout messages', () => {
  const message: ScoutMessage = {
    id: 'message-1', heading: 'Welcome', body: '**Hello** [ordinary text]\n\n[Unsafe](javascript:alert(1))\n\n<script>alert(1)</script>',
    author: 'Scout leader', postedAt: '2027-07-01T12:00:00Z', expiresAt: null
  };
  const manager = { username: 'leader', email: 'leader@example.test', role: 'normal' as const, hasScoutsRole: true, roles: ['scouting'] };

  beforeEach(async () => {
    vi.spyOn(api, 'getCurrentUser').mockResolvedValue(null);
    vi.spyOn(api, 'listScoutMessages').mockResolvedValue([]);
    await TestBed.configureTestingModule({
      imports: [ScoutMessagesPanelComponent, ScoutMessagesPageComponent],
      providers: [provideRouter([])]
    }).compileComponents();
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it('displays public messages safely and does not offer management to guests', async () => {
    vi.mocked(api.listScoutMessages).mockResolvedValue([message]);
    const fixture = TestBed.createComponent(ScoutMessagesPanelComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.textContent).toContain('From your Leaders and Trustees');
    expect(root.textContent).toContain('Welcome');
    expect(root.textContent).toContain('Scout leader');
    expect(root.textContent).toContain('1 Jul 2027, 13:00');
    expect(root.querySelector('.scout-message-body strong')?.textContent).toBe('Hello');
    expect(root.querySelector('.scout-message-body')?.textContent).toContain('[ordinary text]');
    expect(root.querySelector('script')).toBeNull();
    const unsafeLink = root.querySelector('.scout-message-body a');
    expect(unsafeLink).not.toBeNull();
    expect(unsafeLink?.getAttribute('href')).not.toMatch(/^javascript:/i);
    expect(root.querySelector('a[href="/scouts/messages"]')).toBeNull();
    fixture.destroy();
  });

  it('offers management to scouting users even when there are no messages', async () => {
    vi.mocked(api.getCurrentUser).mockResolvedValue(manager);
    const fixture = TestBed.createComponent(ScoutMessagesPanelComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('a[href="/scouts/messages"]')?.textContent).toContain('Edit messages');
    expect(root.querySelector('.scout-messages-card')).toBeNull();
    fixture.destroy();
  });

  it('shows the Isle of Man expiry time to scouting users only', async () => {
    vi.mocked(api.listScoutMessages).mockResolvedValue([{ ...message, expiresAt: '2099-07-01T20:21:00Z' }]);
    for (const [identity, visible] of [[null, false], [manager, true]] as const) {
      vi.mocked(api.getCurrentUser).mockResolvedValue(identity);
      const fixture = TestBed.createComponent(ScoutMessagesPanelComponent);
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();

      const text = (fixture.nativeElement as HTMLElement).textContent;
      expect(text?.includes('· Expires 1 Jul 2099 21:21')).toBe(visible);
      fixture.destroy();
    }
  });

  it('removes expired messages while the dashboard remains open', async () => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2027-07-01T12:00:00Z'));
    vi.mocked(api.listScoutMessages).mockResolvedValue([{ ...message, expiresAt: '2027-07-01T12:00:01Z' }]);
    const fixture = TestBed.createComponent(ScoutMessagesPanelComponent);
    fixture.detectChanges();
    await Promise.resolve();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('.scout-messages-card')).not.toBeNull();

    await vi.advanceTimersByTimeAsync(1000);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('.scout-messages-card')).toBeNull();
    fixture.destroy();
  });

  it('prepopulates the author and submits the message and local expiration', async () => {
    vi.mocked(api.getCurrentUser).mockResolvedValue(manager);
    vi.spyOn(api, 'listManagedScoutMessages').mockResolvedValue({ items: [], page: 1, pageSize: 15, totalCount: 0 });
    const add = vi.spyOn(api, 'addScoutMessage').mockResolvedValue(message);
    const fixture = TestBed.createComponent(ScoutMessagesPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    [...root.querySelectorAll('button')].find(button => button.textContent?.trim() === 'Add')?.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector<HTMLInputElement>('input[name="author"]')?.value).toBe('leader');
    const set = (selector: string, value: string) => {
      const input = root.querySelector<HTMLInputElement | HTMLTextAreaElement>(selector)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    set('[name="heading"]', 'New heading');
    set('[name="body"]', '**Body**');
    set('[name="expiration"]', '2027-07-01T18:00');
    fixture.detectChanges();
    root.querySelector('form')?.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
    expect(add).toHaveBeenCalledWith({
      heading: 'New heading', body: '**Body**', author: 'leader', expirationLocal: '2027-07-01T18:00'
    });
    expect(root.textContent).toContain('Message added successfully.');
  });

  it('requires scouting role and does not load management data for guests', async () => {
    const list = vi.spyOn(api, 'listManagedScoutMessages');
    const fixture = TestBed.createComponent(ScoutMessagesPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('The scouting role is required');
    expect(list).not.toHaveBeenCalled();
  });

  it('selects and confirms deletion of messages on the current page', async () => {
    vi.mocked(api.getCurrentUser).mockResolvedValue(manager);
    const list = vi.spyOn(api, 'listManagedScoutMessages')
      .mockResolvedValueOnce({ items: [message], page: 1, pageSize: 15, totalCount: 1 })
      .mockResolvedValueOnce({ items: [], page: 1, pageSize: 15, totalCount: 0 });
    const remove = vi.spyOn(api, 'deleteScoutMessages').mockResolvedValue();
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const fixture = TestBed.createComponent(ScoutMessagesPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const checkbox = root.querySelector<HTMLInputElement>('input[aria-label="Select all messages on this page"]')!;
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    [...root.querySelectorAll('button')].find(button => button.textContent?.includes('Delete selected'))?.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(remove).toHaveBeenCalledWith(['message-1']);
    expect(list).toHaveBeenCalledTimes(2);
    expect(root.textContent).toContain('Selected messages deleted.');
  });

  it('clears stale selection and retries the requested page after a load failure', async () => {
    vi.mocked(api.getCurrentUser).mockResolvedValue(manager);
    const list = vi.spyOn(api, 'listManagedScoutMessages')
      .mockResolvedValueOnce({ items: [message], page: 1, pageSize: 15, totalCount: 16 })
      .mockRejectedValueOnce(new Error('Page unavailable'))
      .mockResolvedValueOnce({ items: [{ ...message, id: 'message-2' }], page: 2, pageSize: 15, totalCount: 16 });
    const fixture = TestBed.createComponent(ScoutMessagesPageComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    const checkbox = root.querySelector<HTMLInputElement>('input[aria-label="Select all messages on this page"]')!;
    checkbox.checked = true;
    checkbox.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    [...root.querySelectorAll('button')].find(button => button.textContent?.trim() === 'Next')?.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.textContent).toContain('Page unavailable');
    expect(root.querySelector('table')).toBeNull();
    expect(root.textContent).not.toContain('Delete selected');

    [...root.querySelectorAll('button')].find(button => button.textContent?.trim() === 'Try again')?.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(list).toHaveBeenLastCalledWith(2);
    expect(root.textContent).toContain('Page 2 of 2');
    expect(root.querySelector<HTMLInputElement>('input[aria-label="Select all messages on this page"]')?.checked).toBe(false);
    expect(root.querySelector<HTMLButtonElement>('.table-toolbar button')?.disabled).toBe(true);
  });
});
