import { TestBed } from '@angular/core/testing';
import { StatusIndicatorComponent } from './status-indicator.component';

describe('StatusIndicatorComponent', () => {
  it.each([
    ['healthy', 'success', 'lucideCircleCheck'],
    ['failure', 'error', 'lucideCircleX'],
    ['in_progress', 'pending', 'lucideClock'],
    ['cancelled', 'unknown', 'lucideCircleHelp'],
    ['unavailable', 'unknown', 'lucideCircleHelp'],
    ['unexpected', 'unknown', 'lucideCircleHelp']
  ])('shows %s with a %s indicator and accessible text', (status, kind, icon) => {
    const fixture = TestBed.createComponent(StatusIndicatorComponent);
    fixture.componentRef.setInput('status', status);
    fixture.detectChanges();

    const indicator = (fixture.nativeElement as HTMLElement).querySelector(`.px-status--${kind}`);
    expect(indicator?.textContent).toContain(status);
    const svg = indicator?.querySelector('svg');
    expect(svg?.hasAttribute(icon)).toBe(true);
    expect(svg?.getAttribute('aria-hidden')).toBe('true');
  });
});
