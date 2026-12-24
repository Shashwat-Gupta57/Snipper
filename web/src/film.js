// A small working copy of Snipper's video editor.
import { clamp, fit, scene, still } from './art.js'
import { segmented, icon } from './parts.js'
const $ = q => document.querySelector(q), LENGTH = 12
const line = $('#timeline'), cuts = $('#cuts')
let ends = { in: .9, out: 11.2 }, parts = [{ a: 0, b: 4.6 }, { a: 4.6, b: 7, off: true }, { a: 7, b: LENGTH }]
let head = ends.in, chosen = parts[1], speed = 1, playing = !still, muted = false, wide = 0

/** The pieces that stay, in order. */
export const kept = (parts, ends) => parts.filter(p => !p.off).map(p => ({ a: Math.max(p.a, ends.in), b: Math.min(p.b, ends.out) })).filter(p => p.b > p.a)
/** The next moment to show, passing over what was removed; back to the start after the end. */
export function follow(at, pieces) {
  const p = pieces.find(p => at < p.b)
  return p ? Math.max(at, p.a) : pieces[0]?.a ?? at
}
const time = s => `0:${s.toFixed(1).padStart(4, '0')}`

function draw() {
  const [c, w, h] = fit($('#player'), 1.5)
  scene(c, w, h, head)
  const pieces = kept(parts, ends), before = pieces.reduce((n, p) => n + clamp(head - p.a, 0, p.b - p.a), 0), all = pieces.reduce((n, p) => n + p.b - p.a, 0)
  $('#clock').textContent = `${time(before / speed)} / ${time(all / speed)}`
  $('#playhead').style.transform = `translateX(${head / LENGTH * wide}px)`
}
function marks() {
  cuts.replaceChildren(...parts.map(p => {
    const d = document.createElement('div')
    d.className = `${p.off ? 'off' : ''} ${p === chosen ? 'chosen' : ''}`
    d.style.cssText = `left:calc(${p.a / LENGTH * 100}% + 1px);width:calc(${(p.b - p.a) / LENGTH * 100}% - 2px)`
    return d
  }), ...[[0, ends.in], [ends.out, LENGTH]].map(([a, b]) => {
    const d = document.createElement('div')
    d.className = 'off'; d.style.cssText = `left:${a / LENGTH * 100}%;width:${(b - a) / LENGTH * 100}%`
    return d
  }))
  for (const g of line.querySelectorAll('.grip')) g.style.left = ends[g.dataset.end] / LENGTH * 100 + '%'
  $('#remove').textContent = chosen?.off ? 'Restore' : 'Remove'
  line.ariaValueNow = head.toFixed(1); line.ariaValueText = `${head.toFixed(1)} seconds`
  draw()
}
export function strip() {
  const [c, w, h] = fit($('#strip')), n = Math.max(6, Math.round(w / 96)), film = h * .62
  wide = w
  c.fillStyle = '#161618'; c.fillRect(0, 0, w, h)
  for (let i = 0; i < n; i++) {
    c.save(); c.beginPath(); c.rect(i * w / n, 0, w / n - 1, film); c.clip(); c.translate(i * w / n, 0)
    scene(c, w / n, film, (i + .5) / n * LENGTH); c.restore()
  }
  c.fillStyle = muted ? '#454545' : '#4cc2ff'
  for (let x = 1; x < w; x += 4) {
    const s = x / w * LENGTH, loud = muted ? .05 : Math.abs(Math.sin(s * 2.1) * Math.sin(s * 7.3 + 1) * .7 + Math.sin(s * 31) * .3) * (.5 + .5 * Math.sin(s * .9 + 1)) + .06
    const tall = loud * (h - film - 8); c.fillRect(x, (film + h) / 2 - tall / 2, 2, tall)
  }
  draw()
}
function play(on) { playing = on; $('#play').ariaLabel = on ? 'Pause' : 'Play'; icon($('#play'), on ? 'pause' : 'play') }
function goto(s) { head = clamp(s, 0, LENGTH - .01); chosen = parts.find(p => head >= p.a && head < p.b); marks() }
function trim(end, s) { ends[end] = end === 'in' ? clamp(s, 0, ends.out - .5) : clamp(s, ends.in + .5, LENGTH); head = clamp(ends[end], 0, LENGTH - .01); marks() }

export function tick(dt) {
  if (!playing) return
  const pieces = kept(parts, ends)
  if (!pieces.length) return
  head = follow(head + dt * speed, pieces)
  draw()
}
export function setup() {
  segmented($('#speeds'), ['0.5×', '1×', '1.5×', '2×', '4×'], '1×', v => { speed = parseFloat(v); draw() })
  play(playing); strip(); marks()
  $('#play').onclick = () => play(!playing)
  $('#sound').onclick = e => { muted = !muted; const b = e.currentTarget; b.ariaPressed = muted; b.ariaLabel = muted ? 'Bring the sound back' : 'Remove the sound'; icon(b, muted ? 'mute' : 'sound'); strip() }
  $('#split').onclick = () => {
    const i = parts.findIndex(p => head > p.a + .15 && head < p.b - .15)
    if (i < 0) return
    const p = parts[i]; parts.splice(i, 1, { ...p, b: head }, { ...p, a: head }); chosen = parts[i + 1]; marks()
  }
  $('#remove').onclick = () => { chosen ??= parts.find(p => head >= p.a && head < p.b); chosen.off = !chosen.off; marks() }
  let held
  const at = e => { const r = line.getBoundingClientRect(); return (e.clientX - r.x) / r.width * LENGTH }
  const grab = e => { if (held === 'head') goto(at(e)); else trim(held, at(e)) }
  line.addEventListener('pointerdown', e => { held = e.target.dataset.end ?? 'head'; play(false); line.setPointerCapture(e.pointerId); if (held === 'head') grab(e) })
  line.addEventListener('pointermove', e => held && grab(e))
  for (const n of ['pointerup', 'pointercancel']) line.addEventListener(n, () => held = null)
  line.addEventListener('keydown', e => {
    const step = { ArrowLeft: -1, ArrowRight: 1 }[e.key]
    if (!step) return
    e.preventDefault(); play(false)
    const end = e.target.dataset.end, by = step * (e.shiftKey ? 1 : .1)
    if (end) trim(end, ends[end] + by); else goto(head + by)
  })
}
