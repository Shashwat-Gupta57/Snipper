import { readFileSync, readdirSync } from 'node:fs'
import { Marked } from 'marked'

// docs/*.md is the only source of the documentation. This makes docs.html and llms-full.txt from it.
const chapters = () => readdirSync('docs').filter(f => f.endsWith('.md')).sort().map(f => readFileSync(`docs/${f}`, 'utf8').replace(/\r/g, ''))
const slug = s => s.toLowerCase().replace(/<[^>]+>|&[a-z#0-9]+;/g, '').replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '')

function build() {
  const ids = new Set(), toc = []
  const marked = new Marked({
    renderer: {
      heading({ tokens, depth }) {
        const text = this.parser.parseInline(tokens), id = slug(text)
        if (ids.has(id)) throw new Error(`Two headings in docs/ are called "${text}"`)
        ids.add(id)
        if (depth === 1) toc.push({ id, text, parts: [] }); else if (depth === 2) toc.at(-1).parts.push({ id, text })
        return `<h${depth + 1} id="${id}">${text}<a class="here" href="#${id}" aria-label="Link to: ${text.replace(/"/g, '')}">#</a></h${depth + 1}>\n`
      },
      table(token) {
        const cell = (c, tag) => `<${tag}>${this.parser.parseInline(c.tokens)}</${tag}>`
        return `<div class="table" tabindex="0" role="region" aria-label="Table"><table><thead><tr>${token.header.map(c => cell(c, 'th')).join('')}</tr></thead><tbody>${token.rows.map(r => `<tr>${r.map(c => cell(c, 'td')).join('')}</tr>`).join('')}</tbody></table></div>\n`
      },
    },
  })
  const html = chapters().map(md => `<section class="chapter">${marked.parse(md)}</section>`).join('\n')
  for (const [, to] of html.matchAll(/<a href="#([^"]+)"/g)) if (!ids.has(to)) throw new Error(`docs/ links to #${to}, which doesn't exist`)
  const nav = toc.map(c => `<li><a href="#${c.id}">${c.text}</a>${c.parts.length ? `<ul>${c.parts.map(p => `<li><a href="#${p.id}">${p.text}</a></li>`).join('')}</ul>` : ''}</li>`).join('')
  return { html, nav }
}
/** The same words without what only a page needs. */
const plain = () => `# Snipper: the complete documentation

Free, open-source screenshots and screen recording for Windows 11. Code: https://github.com/Shashwat-Gupta57/Snipper
Made from https://snip.talken.in/docs.html. A short version with advice for AI assistants: https://snip.talken.in/llms.txt
Links that begin with # lead to headings in this file.

` + chapters().map(md => md.replace(/<figure[\s\S]*?<\/figure>\n*/g, '').replace(/<\/?kbd>/g, '')).join('\n')

const docs = {
  name: 'docs',
  transformIndexHtml: {
    order: 'pre',
    handler(page, { filename }) {
      if (!filename.endsWith('docs.html')) return
      const { html, nav } = build(), icons = readFileSync('index.html', 'utf8').match(/<svg width="0"[\s\S]*?<\/svg>/)[0]
      return page.replace('<!--icons-->', () => icons).replace('<!--nav-->', () => nav).replace('<!--docs-->', () => html)
    },
  },
  generateBundle() { this.emitFile({ type: 'asset', fileName: 'llms-full.txt', source: plain() }) },
}

// Relative addresses, so the site works at any address.
export default { base: './', plugins: [docs], build: { rollupOptions: { input: ['index.html', 'docs.html'] } } }
