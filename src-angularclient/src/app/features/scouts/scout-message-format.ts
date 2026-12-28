import { createSafeMarkdown } from '../../shared/safe-markdown';

const markdown = createSafeMarkdown();
const localDateTime = new Intl.DateTimeFormat('en-GB', {
  dateStyle: 'medium', timeStyle: 'short', timeZone: 'Europe/Isle_of_Man'
});

export function formatScoutMessageDate(value: string): string {
  return localDateTime.format(new Date(value));
}

export function renderScoutMessage(body: string): string {
  return markdown.parse(body, { async: false });
}
