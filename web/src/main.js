import { Ribbons, clamp, fit, mix, scene, still } from './art.js'
import { setup as setupSnip } from './snip.js'
import * as film from './film.js'
import { segmented } from './parts.js'
const $ = q => document.querySelector(q), $$ = q => [...document.querySelectorAll(q)]

// The springs of Snipper.App/Motion.cs, as CSS easing curves.
function spring(seconds, bounce) {
  const omega = 2 * Math.PI / seconds, zeta = 1 - bounce, damped = omega * Math.sqrt(1 - zeta * zeta)
  return `linear(${Array.from({ length: 41 }, (_, i) => {
    const t = i / 40 * seconds * 1.6
    return i === 40 ? 1 : (1 - Math.exp(-zeta * omega * t) * (Math.cos(damped * t) + zeta * omega / damped * Math.sin(damped * t))).toFixed(4)
  })})`
}
if (CSS.supports('transition-timing-function', 'linear(0, 1)')) {
  document.documentElement.style.setProperty('--open', spring(.42, .28))
  document.documentElement.style.setProperty('--glide', spring(.36, .14))
}

const art = new Ribbons($('#paths')), dark = new Ribbons($('#paths2'))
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
once($$('h2:has(.ln)'), h => h.classList.add('seen'), '0px 0px -12%')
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
  const [c, w, h] = fit(lanes), row = h / 3, side = parseFloat(getComputedStyle($('.record')).paddingLeft), size = clamp(w * .012, 7, 15)
  c.clearRect(0, 0, w, h)
  ;[30, 60, 120].forEach((fps, i) => {
    const y = row * (i + .62), lap = w * 1.35, pace = lap / 2.4, frame = Math.floor(now * fps)
    c.fillStyle = '#0b1220'; c.font = `600 ${clamp(w * .017, 16, 24)}px "Mona Sans Variable", sans-serif`; c.fillText(`${fps} fps`, side, y - size * 1.9)
    c.fillStyle = '#ff5a52'
    for (let n = Math.floor(fps * .42); n >= 0; n--) {
      const x = ((frame - n) / fps * pace + i * 60) % lap - size * 2, fade = 1 - n / (fps * .42)
      c.globalAlpha = n ? .15 + fade * .85 : 1
      if (n) { const tall = size * (.5 + fade * 1.1); c.fillRect(x - 1, y - tall / 2, 2, tall) } else { c.beginPath(); c.arc(x, y, size, 0, 7); c.fill() }
    }
    c.globalAlpha = 1
  })
}

/* Scroll: background, parallax, links */
const sections = $$('[data-art]').map(e => ({ e, art: e.dataset.art.split(',').map(Number) })), floats = $$('[data-par]'), links = $$('.links a')
let places = [], tops = [], scroll = scrollY, look = 0, aim = 0
function layout() {
  art.resize(); dark.resize(); film.strip(); looked = NaN
  floats.forEach(e => e.style.translate = '')
  places = floats.map(e => { const r = e.getBoundingClientRect(); return r.y + scrollY + r.height / 2 })
  tops = sections.map(s => s.e.getBoundingClientRect().y + scrollY)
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
  // Changes over the last half screen before the next section.
  const next = Math.min(n + 1, sections.length - 1), across = clamp(1 - (tops[next] - middle) / (innerHeight * .5)) * (next !== n)
  const [alpha, lift, heat] = sections[n].art.map((v, i) => mix(v, sections[next].art[i], across))
  Object.assign(art, { alpha, heat, lift: lift + (n ? 0 : scroll / innerHeight * .3) })
  if (!still) floats.forEach((e, i) => { const off = middle - places[i]; if (Math.abs(off) < innerHeight * 1.3) e.style.translate = `0 ${(off * +e.dataset.par).toFixed(1)}px` })
  if (visible.has(modes)) frameModes()
  if (visible.has(vault)) {
    const p = ease(clamp((1.05 - vault.getBoundingClientRect().top / innerHeight) / .45))
    $('.shell').style.clipPath = p < 1 ? `inset(0 ${(1 - p) * 38}% round ${(1 - p) * 90}px)` : 'none'
  }
  if (visible.has(ending)) $('.corners').style.setProperty('--s', still ? 0 : (1 - ease(clamp(1 - ending.getBoundingClientRect().top / innerHeight))).toFixed(4))
  const id = sections[n].e.closest('[id]')?.id ?? 'capture', name = sections[n].e.matches('.film') ? 'edit' : sections[n].e.matches('.modes') ? 'capture' : id
  for (const a of links) a.hash === '#' + name ? a.setAttribute('aria-current', 'true') : a.removeAttribute('aria-current')
}

addEventListener('pointermove', e => {
  art.x = e.clientX; art.y = e.clientY
  const r = vault.getBoundingClientRect(); dark.x = e.clientX; dark.y = e.clientY - r.y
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
  if (!art.frozen) art.draw(t)
  if (visible.has(vault)) dark.draw(t)
  if (visible.has(lanes)) drawLanes(still ? 1.3 : t)
  if (visible.has(player)) film.tick(dt)
  if (!still) requestAnimationFrame(frame)
}
layout()
if (still) { addEventListener('scroll', () => requestAnimationFrame(frame), { passive: true }); frame(9000); setTimeout(() => frame(9000), 300) } else requestAnimationFrame(frame)
