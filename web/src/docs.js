import { Cutouts, still } from './art.js'
import { slice, springs } from './parts.js'
const $ = (q, e = document) => e.querySelector(q), $$ = (q, e = document) => [...e.querySelectorAll(q)]
springs(); slice([$('h1')]); requestAnimationFrame(() => $('h1').classList.add('seen'))

/* Search. Each table row, and each part under a heading, is one answer. */
const ask = $('#ask'), input = $('input', ask), list = $('#found')
const small = new Set('a an and the to i do does how can my it is of in on for with me you what where when get want snipper snippers use there this that be'.split(' '))
// Other words people use for the same things.
const same = { screenshots: 'screenshot', picture: 'screenshot', image: 'screenshot', photo: 'screenshot', capture: 'screenshot', film: 'record', video: 'recording', audio: 'sound', voice: 'microphone', mic: 'microphone', mute: 'sound', hotkey: 'shortcut', keybind: 'shortcut', key: 'shortcut', folder: 'save', location: 'save', directory: 'save', delete: 'remove', uninstall: 'remove', trim: 'shorten', cut: 'shorten', fast: 'speed', slow: 'speed', slower: 'speed', faster: 'speed', virus: 'safe', smartscreen: 'warns', blocked: 'warns', cursor: 'pointer', mouse: 'pointer', startup: 'start', boot: 'start', censor: 'blur', hide: 'blur', pixelate: 'blur', framework: 'built', language: 'built', tech: 'built', stack: 'built', colour: 'colours', color: 'colours', colors: 'colours', font: 'type', exit: 'quit', close: 'quit', cost: 'free', price: 'free', ram: 'memory', github: 'code', source: 'code', monitor: 'screen', display: 'screen', smooth: 'frame', fps: 'frame', hevc: '265', factory: 'reset', default: 'reset' }
const stem = w => w.length > 4 ? w.replace(/(ing|ed|es|s)$/, '') : w
const text = e => { const c = e.cloneNode(true); for (const h of $$('.here', c)) h.remove(); return c.textContent.replace(/\s+/g, ' ').trim() }
const answers = []
for (const chapter of $$('.chapter')) {
  const title = text($('h2', chapter))
  let head = $('h2', chapter), words = []
  const add = () => { if (words.length) answers.push({ to: head, title: text(head), body: words.join(' '), where: title }); words = [] }
  for (const e of [...chapter.children].slice(1)) {
    if (/^H[34]$/.test(e.tagName)) { add(); head = e }
    else if (e.matches('.table')) for (const r of $$('tbody tr', e)) {
      const [first, ...rest] = [...r.children].map(text)
      answers.push({ to: r, title: first, body: rest.filter(Boolean).join('. '), where: `${title}, ${text(head).toLowerCase()}` })
    } else if (!e.matches('figure')) words.push(text(e))
  }
  add()
}
for (const a of answers) { a.t = ` ${a.title.toLowerCase()}`; a.weight = /^How do I/.test(a.where) ? 1.5 : /^(Every setting|When something)/.test(a.where) ? 1.3 : /^(How it works|This website)/.test(a.where) ? .8 : 1; a.all = ` ${a.title} ${a.body} ${a.where}`.toLowerCase() }
/** The best answers. A word that few answers have counts more, and answers with all the words come first. */
function find(question) {
  const asked = question.toLowerCase().split(/[^a-z0-9.+]+/).filter(w => w && !small.has(w)).map(w => [stem(w), ...(same[w] ? [stem(same[w])] : [])])
  const has = (s, w) => { const i = s.indexOf(w); return i < 0 ? 0 : /[^a-z0-9]/.test(s[i - 1]) ? (/[a-z0-9]/.test(s[i + w.length] ?? ' ') ? 1 : 1.3) : .3 }
  const rare = asked.map(f => Math.log(1 + answers.length / (1 + answers.filter(a => f.some(w => has(a.all, w))).length)))
  return answers.map(a => {
    let score = 0, hit = 0
    asked.forEach((forms, i) => {
      const s = Math.max(...forms.map((w, n) => (has(a.t, w) * 4 + has(a.all, w)) * (n ? .75 : 1)))
      score += s * rare[i]; if (s) hit++
    })
    return { a, score: score * a.weight * (a.t.trim() === question.trim().toLowerCase() ? 2 : 1) * (hit / asked.length) ** 2 / (1 + a.body.length / 1500) }
  }).filter(x => x.score > .4).sort((x, y) => y.score - x.score).slice(0, 7).map(x => x.a)
}
let shown = [], at = 0
function show() {
  const q = input.value.trim()
  shown = q ? find(q) : []; at = 0
  list.replaceChildren(...shown.map((a, i) => {
    const li = document.createElement('li'), link = document.createElement('a'), [b, s, w] = ['b', 'span', 'small'].map(t => document.createElement(t))
    li.role = 'none'; link.role = 'option'; link.id = `answer${i}`; link.href = '#'; link.tabIndex = -1
    b.textContent = a.title; s.textContent = a.body.length > 150 ? a.body.slice(0, a.body.lastIndexOf(' ', 150)) + '…' : a.body; w.textContent = a.where
    link.append(b, s, w); link.onclick = e => { e.preventDefault(); go(a) }
    link.onpointermove = () => { at = i; mark() }
    li.append(link); return li
  }))
  if (q.length > 2 && !shown.length) { const li = document.createElement('li'); li.className = 'none'; li.textContent = 'Nothing found. Try one or two words, such as sound or folder.'; list.append(li) }
  ask.classList.toggle('open', !!list.children.length); input.ariaExpanded = !!shown.length; mark()
}
function mark() {
  $$('a', list).forEach((l, i) => { l.classList.toggle('at', i === at); l.ariaSelected = i === at })
  shown.length ? input.setAttribute('aria-activedescendant', `answer${at}`) : input.removeAttribute('aria-activedescendant')
}
function close() { ask.classList.remove('open'); input.ariaExpanded = false }
function go({ to }) {
  close(); input.blur()
  const id = to.id || [...$$('h2, h3, h4', to.closest('.chapter'))].findLast(h => h.compareDocumentPosition(to) & 4)?.id
  history.pushState(null, '', '#' + id)
  to.scrollIntoView({ block: to.id ? 'start' : 'center', behavior: 'instant' })
  to.classList.remove('flash'); to.offsetWidth; to.classList.add('flash')
}
if (innerWidth < 560) input.placeholder = 'Search'
input.oninput = input.onfocus = show
input.onkeydown = e => {
  const step = { ArrowDown: 1, ArrowUp: -1 }[e.key]
  if (step && shown.length) { e.preventDefault(); at = (at + step + shown.length) % shown.length; mark(); $('.at', list).scrollIntoView({ block: 'nearest' }) }
  if (e.key === 'Enter' && shown[at]) { e.preventDefault(); go(shown[at]) }
  if (e.key === 'Escape') { e.preventDefault(); input.value = ''; close(); input.blur() }
}
addEventListener('pointerdown', e => { if (!ask.contains(e.target)) close() })
ask.addEventListener('focusout', e => { if (e.relatedTarget && !ask.contains(e.relatedTarget)) close() })
addEventListener('keydown', e => { if (e.key === '/' && !e.ctrlKey && document.activeElement !== input) { e.preventDefault(); input.focus() } })

/* Headings open, the chapter beside the text follows */
const heads = $$('.chapter h2, .chapter h3'), links = new Map($$('.toc a').map(a => [a.hash.slice(1), a])), toc = $('.toc')
if (matchMedia('(max-width: 960px)').matches) $('details', toc).open = false
let now
function follow() {
  const h = heads.findLast(h => h.getBoundingClientRect().top < innerHeight * .3) ?? heads[0]
  if (h === now) return
  now = h
  for (const e of $$('.now', toc)) e.classList.remove('now')
  const chapter = links.get($('h2', h.closest('.chapter')).id), link = links.get(h.id)
  chapter.classList.add('now'); chapter.parentElement.classList.add('now'); link?.classList.add('now')
  const r = (link ?? chapter).getBoundingClientRect(), t = toc.getBoundingClientRect()
  if (r.bottom > t.bottom - 40 || r.top < t.top + 20) toc.scrollTop += r.top - t.top - t.height / 3
}
addEventListener('scroll', follow, { passive: true }); follow()

/* The shapes behind the first words */
const art = new Cutouts($('#paths'), [
  ['disc', '#ffd84d', .9, .3, .2, 0, .3], ['frond', '#1b5a46', .7, 1.1, .8, -.3, .2, 7, .3],
  ['frond', '#ffc2d9', .97, 1.12, .8, -.2, .6, 6, .28], ['frond', '#ff5238', .83, 1.12, .55, .12, 1, 6, .28], ['frond', '#92d5ff', .74, 1.14, .38, .4, 1.3, 5, .3],
])
addEventListener('pointermove', e => { art.x = e.clientX; art.y = e.clientY + scrollY; art.look = (e.clientX / innerWidth - .5) * 2 }, { passive: true })
addEventListener('resize', () => { art.resize(); if (still) art.draw(15) })
function frame(ms) {
  if (scrollY < innerHeight) { art.lift = scrollY / innerHeight; art.draw(ms / 1000 + 14) }
  if (!still) requestAnimationFrame(frame)
}
frame(0)
