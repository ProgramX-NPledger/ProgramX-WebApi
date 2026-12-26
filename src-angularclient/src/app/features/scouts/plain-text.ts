export function plainText(value: string | null): string {
  const template = document.createElement('template');
  template.innerHTML = value ?? '';
  const blocks = new Set(['P', 'DIV', 'LI', 'H1', 'H2', 'H3', 'H4', 'H5', 'H6']);
  const text = (node: Node): string => {
    if (node.nodeType === Node.TEXT_NODE) return node.textContent ?? '';
    if (node instanceof Element && ['SCRIPT', 'STYLE', 'TEMPLATE'].includes(node.tagName)) return '';
    if (node instanceof Element && node.tagName === 'BR') return '\n';
    const children = Array.from(node.childNodes, text).join('');
    return node instanceof Element && blocks.has(node.tagName) ? `${children}\n` : children;
  };
  return text(template.content).trim();
}
