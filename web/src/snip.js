// The island at the top, and taking a real snip of the first screen.
import { clamp, still } from './art.js'
const $ = q => document.querySelector(q)
const island = $('#island'), layer = $('#capture-layer'), sel = $('#sel'), hero = $('.hero'), views = [...island.querySelectorAll('.view')]
let start, box, blob, art, hole

export function show(name) {
  island.dataset.view = name
  for (const v of views) v.inert = v.dataset.name !== name
  measure()
}
function measure() {
  const v = views.find(v => v.dataset.name === island.dataset.view)
  island.style.width = v.offsetWidth + 2 + 'px'; island.style.height = v.offsetHeight + 2 + 'px'
}

/** The hole a snip left closes again. */
function mend() { const h = hole; hole = null; if (h) { h.classList.add('mended'); setTimeout(() => h.remove(), 500) } }

function open() {
  mend()
  scrollTo({ top: 0, behavior: 'instant' })
  layer.hidden = false; layer.className = ''; art.frozen = true
  show('capture')
}
function close() {
  const back = island.contains(document.activeElement)
  layer.hidden = true; start = null; art.frozen = false
  mend(); show('nav')
  if (back) $('#try').focus({ preventScroll: true })
}
function select(x, y) {
  const a = clamp(Math.min(x, start.x), 0, innerWidth), b = clamp(Math.min(y, start.y), 0, innerHeight)
  box = { x: a, y: b, w: clamp(Math.max(x, start.x), 0, innerWidth) - a, h: clamp(Math.max(y, start.y), 0, innerHeight) - b }
  layer.className = 'drawing'
  Object.assign(sel.style, { left: box.x + 'px', top: box.y + 'px', width: box.w + 'px', height: box.h + 'px' })
  $('#size').textContent = `${Math.round(box.w)} × ${Math.round(box.h)}`
}

/** The picture itself: the shapes as they are drawn, and the words and buttons painted at their places. */
function paint() {
  const k = Math.max(2, devicePixelRatio), out = document.createElement('canvas'), c = out.getContext('2d')
  out.width = Math.round(box.w * k); out.height = Math.round(box.h * k)
  c.scale(k, k); c.translate(-box.x, -box.y)
  c.fillStyle = '#0e3b2e'; c.fillRect(0, 0, innerWidth, innerHeight)
  c.drawImage(art.canvas, 0, 0, art.w, art.h)
  for (const e of document.querySelectorAll('[data-snip]')) {
    const s = getComputedStyle(e), r = e.getBoundingClientRect()
    if (e.matches('.btn')) { c.fillStyle = getComputedStyle(e, '::before').backgroundColor; c.fillRect(r.x, r.y, r.width, r.height) }
    c.fillStyle = s.color; c.font = `${s.fontWeight} ${s.fontSize} ${s.fontFamily}`; c.textBaseline = 'alphabetic'
    if ('fontStretch' in c) c.fontStretch = e.matches('h1') ? 'condensed' : 'normal'
    if ('letterSpacing' in c) c.letterSpacing = s.letterSpacing === 'normal' ? '0px' : s.letterSpacing
    const walk = document.createTreeWalker(e, NodeFilter.SHOW_TEXT), range = document.createRange()
    for (let n; (n = walk.nextNode());) for (const m of n.data.matchAll(/\S+/g)) {
      range.setStart(n, m.index); range.setEnd(n, m.index + m[0].length)
      const q = range.getBoundingClientRect(), f = c.measureText(m[0])
      c.fillText(m[0], q.x, q.y + (q.height + f.fontBoundingBoxAscent - f.fontBoundingBoxDescent) / 2)
    }
  }
  return out
}
function finish() {
  start = null
  if (box.w < 8 || box.h < 8) { layer.className = ''; return }
  paint().toBlob(b => {
    blob = b
    const img = $('#thumb img'), at = { ...box }
    URL.revokeObjectURL(img.src); img.src = URL.createObjectURL(b)
    img.onload = async () => {
      if (layer.hidden) return
      layer.hidden = true; art.frozen = false
      const place = { left: at.x + 'px', top: at.y + 'px', width: at.w + 'px', height: at.h + 'px' }
      hole = Object.assign(document.createElement('div'), { className: 'hole' }); Object.assign(hole.style, place); hero.append(hole)
      if (!still) {
        // The piece comes off the page and goes down to the toolbar.
        const piece = Object.assign(new Image(), { className: 'piece', src: img.src, alt: '' }); Object.assign(piece.style, place); document.body.append(piece)
        const down = `translate(${innerWidth / 2 - at.x - at.w / 2}px, ${innerHeight - 45 - at.y - at.h / 2}px)`
        await piece.animate([{ transform: 'none' }, { transform: 'translate(0, -26px) rotate(-4deg) scale(1.04)', offset: .4, easing: 'cubic-bezier(.6, 0, .8, .4)' }, { transform: `${down} rotate(8deg) scale(${Math.min(.3, 90 / at.w)})` }], { duration: 850, easing: 'cubic-bezier(.2, .9, .3, 1)' }).finished
        piece.remove()
      }
      large(false); $('#resultText').textContent = `${Math.round(at.w)} × ${Math.round(at.h)}`; show('result')
    }
  })
}
function large(on) { $('[data-name=result]').classList.toggle('large', on); $('#thumb').ariaExpanded = on; $('#thumb').ariaLabel = on ? 'Make smaller' : 'Enlarge' }

const acts = {
  close, new: open,
  save() { const a = document.createElement('a'); a.href = $('#thumb img').src; a.download = 'Snip.png'; a.click(); say('Saved') },
  copy() { navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]).then(() => say('Copied'), () => say('Copying is blocked, use Save')) },
}
function say(text) { $('#resultText').textContent = text; measure() }

export function setup(ribbons) {
  art = ribbons
  show('nav'); document.fonts.ready.then(measure); addEventListener('resize', measure)
  requestAnimationFrame(() => island.classList.add('in'))
  $('#try').onclick = open
  $('#thumb').onclick = () => { large(!$('[data-name=result]').classList.contains('large')); measure() }
  island.addEventListener('click', e => acts[e.target.closest('[data-act]')?.dataset.act]?.())
  addEventListener('keydown', e => {
    if (e.key === 'Escape' && island.dataset.view !== 'nav') close()
    // Without a mouse: Enter takes the headline.
    if (e.key === 'Enter' && !layer.hidden && !island.contains(document.activeElement)) {
      e.preventDefault()
      const r = $('h1').getBoundingClientRect(); start = { x: r.x - 20, y: r.y - 20 }; select(r.right + 20, r.bottom + 20); finish()
    }
  })
  layer.addEventListener('pointerdown', e => { layer.setPointerCapture(e.pointerId); start = { x: e.clientX, y: e.clientY } })
  layer.addEventListener('pointermove', e => start && select(e.clientX, e.clientY))
  layer.addEventListener('pointerup', () => start && layer.className ? finish() : start = null)
  layer.addEventListener('pointercancel', close)
  addEventListener('scroll', () => { if (!layer.hidden && scrollY > 4) close() }, { passive: true })

  // With a mouse, dragging anywhere on the first screen starts it too.
  hero.addEventListener('pointerdown', e => {
    if (e.pointerType !== 'mouse' || e.button || e.target.closest('a, button') || scrollY > innerHeight * .2) return
    const from = { x: e.clientX, y: e.clientY }
    const move = m => {
      if (Math.hypot(m.clientX - from.x, m.clientY - from.y) < 6) return
      stop(); mend(); layer.hidden = false; art.frozen = true; show('capture')
      layer.setPointerCapture(m.pointerId); start = from; select(m.clientX, m.clientY)
    }
    const stop = () => { removeEventListener('pointermove', move); removeEventListener('pointerup', stop) }
    addEventListener('pointermove', move); addEventListener('pointerup', stop)
  })
  if (matchMedia('(pointer: coarse)').matches) $('#captureHint').textContent = 'Drag over a part'
  setTimeout(() => $('.hero').classList.add('framed'), still ? 0 : 900)
}
