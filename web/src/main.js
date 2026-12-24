import { Cutouts, clamp, fit, mix, scene, still } from './art.js'
import { setup as setupSnip } from './snip.js'
import * as film from './film.js'
import { segmented, slice, springs } from './parts.js'
const $ = q => document.querySelector(q), $$ = q => [...document.querySelectorAll(q)]

springs()
slice($$('h1, h2:has(.ln)'))
const art = new Cutouts($('#paths'), [
  ['disc', '#ff5238', .83, .6, .25, 0, .25],
  ['frond', '#1b5a46', .57, 1.1, .7, -.25, .15, 7, .3], ['frond', '#1b5a46', 1.02, .5, .62, -.5, .2, 6, .3],
  ['frond', '#cbb9ff', .74, 1.08, .66, -.12, .5, 6, .27], ['frond', '#92d5ff', .95, 1.1, .78, .1, .8, 7, .27],
  ['frond', '#ffd84d', .85, 1.12, .52, .3, 1.15, 5, .29], ['frond', '#ffc2d9', .66, 1.13, .36, .35, 1.4, 5, .3],
]), pale = new Cutouts($('#paths2'), [
  ['frond', '#bba6fb', .92, .3, .8, .5, .5, 7, .3], ['frond', '#bba6fb', .5, 1.02, .8, -.5, .3, 6, .3], ['disc', '#ffd84d', .9, .84, .17, 0, .6], ['frond', '#0e3b2e', .97, 1.02, .5, -.25, 1, 6, .28],
])
setupSnip(art)
film.setup()

/* One key */
const desk = $('.key .screen'), cap = $('.cap')
function press() {
  cap.classList.add('down'); setTimeout(() => cap.classList.remove('down'), 130)
  desk.classList.toggle('away')
}
cap.onclick = press
segmented($('#edges'), ['Top', 'Bottom', 'Left', 'Right'], 'Top', edge => {
  // Leaves, moves out of sight, and comes in from the other side.
  desk.classList.add('away')
  setTimeout(() => {
    desk.classList.add('no-anim'); desk.dataset.edge = edge; desk.offsetWidth
    desk.classList.remove('no-anim'); desk.offsetWidth; desk.classList.remove('away')
  }, still ? 0 : 230)
})
desk.classList.add('away')

/* Marks on the picture */
const mosaic = $('.mosaic'), NS = 'http://www.w3.org/2000/svg'
for (let i = 0; i < 24; i++) {
  const r = document.createElementNS(NS, 'rect'), v = 150 + (i * 53 % 70)
  for (const [k, n] of Object.entries({ x: 680 + i % 8 * 16, y: 338 + (i >> 3) * 11, width: 16.5, height: 11.5, fill: `rgb(${v} ${v + 8} ${v + 18})` })) r.setAttribute(k, n)
  mosaic.append(r)
}
const tools = { Crop: 'crop', Draw: 'pen', Highlight: 'mark', Arrow: 'arrow', Box: 'box', Text: 'text', Blur: 'blur' }
function mark(name, on) {
  $(`[data-mark=${name}]`).classList.toggle('on', on)
  $(`[data-tool=${name}]`).ariaPressed = on
}
$('#tools').innerHTML = Object.entries(tools).map(([n, i]) => `<button data-tool="${n}" aria-label="${n}" aria-pressed="false"><svg class="i"><use href="#i-${i}"/></svg><span aria-hidden="true">${n}</span></button>`).join('')
let touched = false
$('#tools').onclick = e => {
  const b = e.target.closest('button')
  if (b) { touched = true; mark(b.dataset.tool, b.ariaPressed !== 'true') }
}

/* Once, when first seen */
const once = (elements, run, margin = '0px 0px -22%') => {
  const seen = new IntersectionObserver(list => { for (const e of list) if (e.isIntersecting) { seen.unobserve(e.target); run(e.target) } }, { rootMargin: margin })
  for (const e of elements) seen.observe(e)
}
once($$('h1, h2:has(.ln)'), h => h.classList.add('seen'), '0px 0px -12%')
once([desk], () => setTimeout(press, 250), '0px 0px -45%')
once([$('#ticket')], () => ['Highlight', 'Blur', 'Box', 'Draw', 'Arrow', 'Text'].forEach((n, i) => setTimeout(() => touched || mark(n, true), still ? 0 : 300 + i * 330)), '0px 0px -40%')
const lit = new IntersectionObserver(list => list.forEach(e => e.target.classList.toggle('lit', e.isIntersecting || e.boundingClientRect.top < 0)), { rootMargin: '0px 0px -28%' })
$$('.nos li').forEach(e => lit.observe(e))

/* What is on screen is animated, the rest is not. */
const visible = new Set()
const watch = new IntersectionObserver(list => {
  list.forEach(e => e.isIntersecting ? visible.add(e.target) : visible.delete(e.target))
  if (still) requestAnimationFrame(frame) // nothing else draws what just came into view
})
const modes = $('.modes'), lanes = $('#lanes'), vault = $('.vault'), player = $('#player'), ending = $('.get-it'), scenes = $$('.scene')
for (const e of [modes, lanes, vault, player, ending, ...scenes]) watch.observe(e)

/* Area, window, full screen. Percent of the stage: left, top, width, height. */
const words = $$('.word'), pick = $('.pick'), tag = $('.pick span'), front = $('.front')
const frames = [[13, 38, 41, 33], [40, 12, 52, 62], [0, 0, 100, 100]]
const ease = k => k * k * (3 - 2 * k)
function frameModes() {
  const p = clamp(-modes.getBoundingClientRect().top / (modes.offsetHeight - innerHeight)) * 2.7 - .1
  const at = clamp(p <= 1 ? ease(clamp((p - .4) / .5)) : 1 + ease(clamp((p - 1.4) / .5)), 0, 2)
  const i = Math.min(1, Math.floor(at)), k = at - i, [x, y, w, h] = frames[i].map((v, n) => mix(v, frames[i + 1][n], k))
  Object.assign(pick.style, { left: x + '%', top: y + '%', width: w + '%', height: h + '%' })
  tag.textContent = `${Math.round(w * 25.6)} × ${Math.round(h * 14.4)}`
  words.forEach((e, n) => e.style.setProperty('--a', clamp(1 - Math.abs(at - n)).toFixed(3)))
  const covered = clamp(1 - Math.abs(at - 1))
  front.style.opacity = 1 - covered * .88; front.style.transform = `translate(${-covered * 7}%, ${covered * 5}%)`
}

/* 30, 60 and 120 frames per second */
function drawLanes(now) {
  const [c, w, h] = fit(lanes), row = h / 3, side = parseFloat(getComputedStyle($('.record')).paddingLeft), size = clamp(w * .021, 13, 30)
  c.clearRect(0, 0, w, h)
  ;[30, 60, 120].forEach((fps, i) => {
    const y = row * (i + .6), lap = w * 1.35, pace = lap / 2.4, frame = Math.floor(now * fps)
    c.fillStyle = '#0b1f18'; c.font = `800 ${clamp(w * .03, 24, 46)}px "Bricolage Grotesque Variable", sans-serif`; if ('fontStretch' in c) c.fontStretch = 'condensed'
    c.fillText(`${fps} fps`, side, y + size * .5)
    for (let n = Math.floor(fps * .42); n >= 0; n--) {
      const x = ((frame - n) / fps * pace + i * 60) % lap - size * 2, fade = 1 - n / (fps * .42)
      // A strip of paper for each frame, the newest one whole.
      c.globalAlpha = n ? .12 + fade * .88 : 1; c.fillStyle = n ? '#ffd84d' : '#f4f7f0'
      c.beginPath()
      if (n) { const tall = size * (.5 + fade * 1.3); c.moveTo(x - 1, y - tall / 2); c.lineTo(x + 2.5, y - tall / 2 - 2); c.lineTo(x + 1.5, y + tall / 2); c.lineTo(x - 1.5, y + tall / 2) }
      else for (let a = 0; a < 15; a++) c.lineTo(x + Math.cos(a * .4189) * size, y + Math.sin(a * .4189) * size)
      c.fill()
    }
    c.globalAlpha = 1
  })
}

/* Scissors cut along the end of each sheet as the next one comes */
const sheets = $$('[data-cut]').map((e, i) => {
  const box = document.createElement('div'), clip = `edge${i}`
  box.className = 'cut'; box.ariaHidden = 'true'
  box.innerHTML = `<svg class="next"><clipPath id="${clip}"><path/></clipPath><path fill="var(--g, var(--pine))"/><g clip-path="url(#${clip})" fill="none" stroke="#05140e"><path stroke-width="20" stroke-opacity=".08"/><path stroke-width="11" stroke-opacity=".1"/><path stroke-width="4" stroke-opacity=".14"/></g></svg>
    <svg class="line"><path class="dash" fill="none" stroke="${e.dataset.cut}" stroke-width="2.5"/></svg>
    <svg class="snips" viewBox="0 0 76 56"><g><path d="M34 28 73 16c2 3-1 6-5 7L36 31z" fill="#f4f7f0"/><circle cx="16" cy="40" r="9" fill="none" stroke="${e.dataset.snips}" stroke-width="6"/><path d="m22 34 13-7" stroke="${e.dataset.snips}" stroke-width="6"/></g><g><path d="M34 28 73 40c2-3-1-6-5-7L36 25z" fill="#dfe6da"/><circle cx="16" cy="16" r="9" fill="none" stroke="${e.dataset.snips}" stroke-width="6"/><path d="m22 22 13 7" stroke="${e.dataset.snips}" stroke-width="6"/></g><circle cx="35" cy="28" r="2.6" fill="#0b1f18"/></svg>`
  e.prepend(box)
  return { e, box, y: x => 40 + 19 * Math.sin(x / 210 + i * 2.1) + 8 * Math.sin(x / 77 + i) }
})
function shapeEdges() {
  for (const { box, y } of sheets) {
    const w = innerWidth, line = []
    for (let x = -30; x <= w + 40; x += 34) line.push(`${x} ${y(x).toFixed(1)}`)
    const d = 'M' + line.join('L'), [clip, fill, ...shade] = box.querySelectorAll('.next path')
    for (const p of [clip, fill]) p.setAttribute('d', `${d}V91H-30z`)
    for (const p of [...shade, box.querySelector('.dash')]) p.setAttribute('d', d)
  }
}
function cutEdges() {
  for (const { e, box, y } of sheets) {
    const top = e.getBoundingClientRect().top
    if (top < -60 || top > innerHeight + 90) continue
    const x = still ? innerWidth + 99 : clamp((innerHeight * .97 - top) / (innerHeight * .72)) * (innerWidth + 160) - 60, [next, line, snips] = box.children
    // Past the scissors the offcut still hangs on.
    next.style.clipPath = `polygon(0 0, ${x}px 0, ${x}px ${y(x)}px, ${x + 240}px 100%, 0 100%)`
    line.style.clipPath = `inset(-9px 0 -9px ${Math.max(0, x + 30)}px)`
    const slope = Math.atan2(y(x + 24) - y(x - 24), 48), open = 5 + 13 * Math.abs(Math.sin(x / 38))
    snips.style.transform = `translate(${x}px, ${y(x)}px) rotate(${slope}rad)`
    snips.children[0].style.transform = `rotate(${-open + 9}deg)`; snips.children[1].style.transform = `rotate(${open - 9}deg)`
  }
}

/* Scroll: parallax, links */
const sections = $$('main > section'), floats = $$('[data-par]'), links = $$('.links a')
let places = [], tops = [], scroll = scrollY, look = 0, aim = 0
function layout() {
  art.resize(); pale.resize(); shapeEdges(); film.strip(); looked = NaN
  floats.forEach(e => e.style.translate = '')
  places = floats.map(e => { const r = e.getBoundingClientRect(); return r.y + scrollY + r.height / 2 })
  tops = sections.map(e => e.getBoundingClientRect().y + scrollY)
}
let looked = NaN
function paintScenes() {
  for (const s of scenes) if (visible.has(s) || Number.isNaN(looked)) { const [c, w, h] = fit(s, 1.5); scene(c, w, h, +s.dataset.t, look) }
  looked = look
}
function onScroll(k) {
  scroll = still ? scrollY : mix(scroll, scrollY, k)
  if (Math.abs(scroll - scrollY) < .2) scroll = scrollY
  const middle = scroll + innerHeight / 2
  let n = tops.findLastIndex(t => t <= middle); n = Math.max(0, n)
  art.lift = scroll / innerHeight; pale.lift = clamp((middle - tops[sections.indexOf(vault)]) / vault.offsetHeight, -1, 1) * .4; art.look = pale.look = look
  if (!still) floats.forEach((e, i) => { const off = middle - places[i]; if (Math.abs(off) < innerHeight * 1.3) e.style.translate = `0 ${(off * +e.dataset.par).toFixed(1)}px` })
  cutEdges()
  if (visible.has(modes)) frameModes()
  if (visible.has(vault)) {
    const p = ease(clamp((1.05 - vault.getBoundingClientRect().top / innerHeight) / .45))
    const a = (1 - p) * 38
    $('.shell').style.clipPath = p < 1 ? `polygon(${a}% ${40 * (1 - p)}px, ${100 - a * .9}% 0, ${100 - a}% 100%, ${a * .92}% 100%)` : 'none'
  }
  if (visible.has(ending)) ending.style.setProperty('--s', still ? 0 : (1 - ease(clamp(1 - ending.getBoundingClientRect().top / innerHeight))).toFixed(4))
  const id = sections[n].id, name = sections[n].matches('.film') ? 'edit' : sections[n].matches('.modes') ? 'capture' : id
  for (const a of links) a.hash === '#' + name ? a.setAttribute('aria-current', 'true') : a.removeAttribute('aria-current')
}

addEventListener('pointermove', e => {
  art.x = e.clientX; art.y = e.clientY
  const r = vault.getBoundingClientRect(); pale.x = e.clientX; pale.y = e.clientY - r.y
  aim = e.clientX / innerWidth * 2 - 1
}, { passive: true })

/* Buttons lean towards the pointer */
if (!still && matchMedia('(hover: hover)').matches) for (const b of $$('.btn')) {
  b.addEventListener('pointermove', e => { const r = b.getBoundingClientRect(); b.style.translate = `${(e.clientX - r.x - r.width / 2) * .12}px ${(e.clientY - r.y - r.height / 2) * .22}px` })
  b.addEventListener('pointerleave', () => b.style.translate = '')
}

new ResizeObserver(() => { layout(); if (still) frame(9000) }).observe(document.body)
document.fonts.ready.then(() => layout())
let last = 0
function frame(ms) {
  const dt = Math.min(.1, (ms - last) / 1000), t = ms / 1000 + 6
  last = ms
  onScroll(1 - Math.exp(-dt * 14))
  look = still ? 0 : mix(look, aim, 1 - Math.exp(-dt * 5))
  if (!(Math.abs(look - looked) < .004)) paintScenes()
  if (!art.frozen && scrollY < innerHeight * 1.1) art.draw(t)
  if (visible.has(vault)) pale.draw(t)
  if (visible.has(lanes)) drawLanes(still ? 1.3 : t)
  if (visible.has(player)) film.tick(dt)
  if (!still) requestAnimationFrame(frame)
}
layout()
if (still) { addEventListener('scroll', () => requestAnimationFrame(frame), { passive: true }); frame(9000); setTimeout(() => frame(9000), 300) } else requestAnimationFrame(frame)
