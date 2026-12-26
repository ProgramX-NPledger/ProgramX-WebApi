import { describe, expect, it } from 'vitest';
import { activityDescription } from './activity-description';

describe('activity descriptions', () => {
  it('renders Markdown and extracts tags without altering links, code or images', () => {
    const result = activityDescription([
      '# Heading',
      '',
      '**Bold** and *italic* [Outdoors] [outdoors]',
      '',
      '- One',
      '- Two',
      '',
      '[Read [more]](https://example.org/path) and `[code] <script>`',
      '',
      '```html',
      '<script>[inside code]</script>',
      '```',
      '',
      '![Photo [caption]](https://example.org/photo.png)',
      '',
      '<https://example.org>'
    ].join('\n'));

    expect(result.tags).toEqual(['Outdoors']);
    const root = document.createElement('div');
    root.innerHTML = result.html;
    expect(root.querySelector('h1')?.textContent).toBe('Heading');
    expect(root.querySelector('strong')?.textContent).toBe('Bold');
    expect(root.querySelector('em')?.textContent).toBe('italic');
    expect(root.querySelectorAll('li')).toHaveLength(2);
    expect(root.querySelector('a')?.getAttribute('href')).toBe('https://example.org/path');
    expect(root.querySelector('a')?.textContent).toBe('Read [more]');
    expect(root.querySelector('code')?.textContent).toBe('[code] <script>');
    expect(root.querySelector('pre code')?.textContent).toContain('<script>[inside code]</script>');
    expect(root.querySelector('script')).toBeNull();
    expect(root.querySelector('img')).toBeNull();
    expect(root.textContent).toContain('Photo [caption]');
    expect(root.querySelectorAll('a')[1]?.getAttribute('href')).toBe('https://example.org');
  });

  it('handles HTML-wrapped descriptions, reference links and escaped brackets', () => {
    const result = activityDescription('<p>[Label][ref] and \\[literal\\] [Tag]</p>\n\n[ref]: https://example.org');
    expect(result.tags).toEqual(['Tag']);
    const root = document.createElement('div');
    root.innerHTML = result.html;
    expect(root.querySelector('a')?.textContent).toBe('Label');
    expect(root.textContent).toContain('[literal]');
  });

  it('does not turn a description containing only tags into content', () => {
    expect(activityDescription('[Camp]')).toEqual({ html: '', tags: ['Camp'] });
    expect(activityDescription('---').html).toContain('<hr>');
  });
});
