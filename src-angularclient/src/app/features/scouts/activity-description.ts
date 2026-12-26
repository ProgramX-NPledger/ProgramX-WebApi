import { Lexer, Marked } from 'marked';
import { plainText } from './plain-text';

const escapeHtml = (value: string): string => value.replace(/[&<>"']/g, character =>
  ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[character]!);

const markdown = new Marked({
  breaks: true,
  renderer: {
    html: ({ text }) => escapeHtml(text),
    image: ({ text }) => escapeHtml(text)
  }
});

function descriptionText(value: string | null): string {
  const source = value ?? '';
  let prefix = 'PROGRAMXMARKDOWNPLACEHOLDER';
  while (source.includes(prefix)) prefix += 'X';
  const fragments: string[] = [];
  const tokenizer = new Lexer().tokenizer;
  let protectedSource = '';
  for (let index = 0; index < source.length;) {
    const remaining = source.slice(index);
    const lineStart = index === 0 || source[index - 1] === '\n';
    const token = (lineStart ? tokenizer.fences(remaining) ?? tokenizer.code(remaining) : undefined)
      ?? (source[index] === '`' ? tokenizer.codespan(remaining) : undefined)
      ?? (source[index] === '<' ? tokenizer.autolink(remaining) : undefined);
    if (token) {
      protectedSource += `${prefix}${fragments.length}END`;
      fragments.push(token.raw);
      index += token.raw.length;
    } else {
      protectedSource += source[index++];
    }
  }
  let text = plainText(protectedSource);
  fragments.forEach((fragment, index) => {
    text = text.replace(`${prefix}${index}END`, () => fragment);
  });
  return text;
}

export function activityDescription(value: string | null): { html: string; tags: string[] } {
  const tokens = markdown.lexer(descriptionText(value));
  const protectedTokens = new WeakSet<object>();
  markdown.walkTokens(tokens, token => {
    if (token.type === 'link' || token.type === 'image') {
      markdown.walkTokens([token], child => { protectedTokens.add(child); });
    }
  });
  const tags = new Map<string, string>();
  markdown.walkTokens(tokens, token => {
    if (token.type !== 'text' || protectedTokens.has(token) || Array.isArray(token.tokens) || typeof token.text !== 'string') return;
    token.text = token.text.replace(/\[([^\[\]\r\n]+)\]/g, (match, content: string) => {
      const tag = content.trim();
      if (!tag) return match;
      if (!tags.has(tag.toLowerCase())) tags.set(tag.toLowerCase(), tag);
      return '';
    });
  });
  const html = markdown.parser(tokens);
  return { html: plainText(html) || html.includes('<hr>') ? html : '', tags: [...tags.values()] };
}
