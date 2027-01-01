import { TestBed } from '@angular/core/testing';
import { api } from '../../core/api';
import { TermRoadmapComponent } from './term-roadmap.component';

describe('Term roadmap', () => {
  const terms = [
    { id: '1', name: 'Winter term', startDate: '2026-12-30T00:00:00+00:00', endDate: '2027-01-12T00:00:00+00:00', isCurrent: true },
    { id: '2', name: 'Spring term', startDate: '2027-02-01', endDate: '2027-02-01', isCurrent: false }
  ];

  beforeEach(() => {
    vi.spyOn(api, 'listScoutScoreTerms').mockResolvedValue(terms);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it('shows each Monday including partial weeks and marks today in the correct week', async () => {
    vi.setSystemTime(new Date('2027-01-05T12:00:00Z'));
    const fixture = TestBed.createComponent(TermRoadmapComponent);
    fixture.componentRef.setInput('activityDate', '2027-01-10');
    fixture.componentRef.setInput('activityType', 'meeting');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('h2')?.textContent).toBe('Winter term');
    expect(Array.from(root.querySelectorAll('.roadmap-accessible time'), item => item.getAttribute('datetime')))
      .toEqual(['2026-12-28', '2027-01-04', '2027-01-11']);
    expect(root.querySelectorAll('.station-dot')).toHaveLength(3);
    expect(root.querySelectorAll('.previous-week-dot')).toHaveLength(1);
    expect(root.querySelectorAll('.roadmap-accessible li')[0].textContent).toContain('Before activity');
    expect(root.querySelectorAll('.roadmap-accessible li')[1].textContent).not.toContain('Before activity');
    expect(root.querySelectorAll('.today-arrow')).toHaveLength(1);
    expect(root.querySelectorAll('.roadmap-accessible li')[1].textContent).toContain('Today: 5 Jan 2027');
    expect(root.querySelectorAll('.activity-arrow')).toHaveLength(1);
    expect(root.querySelector('.activity-label')?.textContent).toContain('Activity: 10 Jan 2027');
    expect(root.querySelectorAll('.roadmap-accessible li')[1].textContent).toContain('Activity: 10 Jan 2027');
    expect(root.querySelector('.roadmap-card.event')).toBeNull();

    fixture.componentRef.setInput('activityDate', '2026-12-30');
    fixture.detectChanges();
    expect(root.querySelector('h2')?.textContent).toBe('Winter term');
    expect(root.querySelectorAll('.roadmap-accessible li')[0].textContent).toContain('Activity: 30 Dec 2026');
    expect(root.querySelectorAll('.roadmap-accessible li')[1].textContent).toContain('Today: 5 Jan 2027');
    expect(root.querySelectorAll('.previous-week-dot')).toHaveLength(0);
    fixture.componentRef.setInput('activityDate', '2027-01-12');
    fixture.detectChanges();
    expect(root.querySelector('h2')?.textContent).toBe('Winter term');
    expect(root.querySelectorAll('.previous-week-dot')).toHaveLength(2);

    fixture.componentRef.setInput('activityDate', '2027-02-01');
    fixture.detectChanges();
    expect(root.querySelector('h2')?.textContent).toBe('Spring term');
    expect(root.querySelectorAll('.station-dot')).toHaveLength(1);
    expect(root.querySelector('.today-arrow')).toBeNull();
    expect(api.listScoutScoreTerms).toHaveBeenCalledOnce();
  });

  it.each([
    '2026-12-27T12:00:00Z',
    '2027-01-18T12:00:00Z'
  ])('omits today when it falls outside the displayed weeks', async now => {
    vi.setSystemTime(new Date(now));
    const fixture = TestBed.createComponent(TermRoadmapComponent);
    fixture.componentRef.setInput('activityDate', '2027-01-10');
    fixture.componentRef.setInput('activityType', 'meeting');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.today-arrow')).toBeNull();
    expect(root.querySelectorAll('.previous-week-dot')).toHaveLength(1);
    expect(root.textContent).not.toContain('Today:');
  });

  it('marks today in a displayed partial week', async () => {
    vi.setSystemTime(new Date('2026-12-29T12:00:00Z'));
    const fixture = TestBed.createComponent(TermRoadmapComponent);
    fixture.componentRef.setInput('activityDate', '2027-01-10');
    fixture.componentRef.setInput('activityType', 'meeting');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.today-label')?.textContent).toContain('Today: 29 Dec 2026');
  });

  it('uses the event colour and wraps the route as the card resizes', async () => {
    vi.mocked(api.listScoutScoreTerms).mockResolvedValue([
      { ...terms[0], endDate: '2027-01-25' }
    ]);
    const fixture = TestBed.createComponent(TermRoadmapComponent);
    fixture.componentRef.setInput('activityDate', '2027-01-10');
    fixture.componentRef.setInput('activityType', 'event');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.roadmap-card.event')).not.toBeNull();
    expect(root.querySelectorAll('.station-dot')).toHaveLength(5);
    expect(root.querySelector('.route-line')?.getAttribute('d')).toContain('L 550 60 L 575 85 L 575 185 L 550 210');
    expect(root.querySelector('svg')?.getAttribute('viewBox')).toBe('0 0 600 310');

    vi.spyOn(fixture.nativeElement, 'getBoundingClientRect').mockReturnValue(new DOMRect(0, 0, 334, 300));
    window.dispatchEvent(new Event('resize'));
    fixture.detectChanges();
    expect(root.querySelector('svg')?.getAttribute('viewBox')).toBe('0 0 300 460');
    expect(Array.from(root.querySelectorAll('.station-dot'), station => [station.getAttribute('cx'), station.getAttribute('cy')]))
      .toEqual([['75', '60'], ['225', '60'], ['225', '210'], ['75', '210'], ['75', '360']]);

    vi.mocked(fixture.nativeElement.getBoundingClientRect).mockReturnValue(new DOMRect(0, 0, 184, 300));
    window.dispatchEvent(new Event('resize'));
    fixture.detectChanges();
    expect(root.querySelector('svg')?.getAttribute('viewBox')).toBe('0 0 150 760');
    expect(root.querySelectorAll('.station-dot')).toHaveLength(5);
    expect(root.querySelector('.station-label')?.getAttribute('text-anchor')).toBe('start');
    expect(root.querySelector('.activity-label')?.textContent).toContain('Activity: 10 Jan 2027');
  });

  it('reports a missing term and allows a failed lookup to be retried', async () => {
    vi.mocked(api.listScoutScoreTerms).mockRejectedValueOnce(new Error('Unavailable')).mockResolvedValueOnce([]);
    const fixture = TestBed.createComponent(TermRoadmapComponent);
    fixture.componentRef.setInput('activityDate', '2027-01-10');
    fixture.componentRef.setInput('activityType', 'meeting');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('[role="alert"]')?.textContent).toContain('Term information is unavailable');
    root.querySelector<HTMLButtonElement>('button')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(root.querySelector('[role="status"]')?.textContent).toContain('No term was found');
  });
});
