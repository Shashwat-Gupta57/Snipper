// Every picture on the site is cut out here: the shapes behind the words, and the landscape used as wallpaper and as the video.
export const still = matchMedia('(prefers-reduced-motion: reduce)').matches
export const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v))
export const mix = (a, b, k) => a + (b - a) * k
const rgb = hex => [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16))
const colour = (a, b, k) => `rgb(${rgb(a).map((v, i) => Math.round(mix(v, rgb(b)[i], k))).join(' ')})`

/** Fits a canvas's pixels to its size on the page and returns its context, in CSS pixels. */
export function fit(canvas, most = 2) {
  const { clientWidth: w, clientHeight: h } = canvas, ratio = Math.min(devicePixelRatio, most), c = canvas.getContext('2d')
  const W = Math.round(w * ratio), H = Math.round(h * ratio)
  if (canvas.width !== W || canvas.height !== H) { canvas.width = W; canvas.height = H }
  c.setTransform(ratio, 0, 0, ratio, 0, 0)
  return [c, w, h]
}

/** A closed, smooth outline through points. */
function outline(points) {
  const p = new Path2D(), n = points.length, half = i => [(points[i % n][0] + points[(i + 1) % n][0]) / 2, (points[i % n][1] + points[(i + 1) % n][1]) / 2]
  p.moveTo(...half(0))
  for (let i = 1; i <= n; i++) p.quadraticCurveTo(...points[i % n], ...half(i))
  p.closePath()
  return p
}
/** A frond one unit tall, growing up from 0, 0. Every number gives another, always the same one. */
function frond(lobes, wide, seed) {
  const odd = i => { const v = Math.sin(seed * 91.7 + i * 37.3) * 4371.3; return v - Math.floor(v) }
  const side = s => Array.from({ length: lobes }, (_, i) => {
    const v = i / lobes, step = 1 / lobes, long = wide * Math.sin(Math.PI * (.2 + v * .72)) * (.75 + odd(i + (s > 0 ? 9 : 0)) * .5), up = v + step * (.5 + odd(i + 20) * .3)
    return [[s * .05, -v - step * .06], [s * long * .8, -up + step * .06], [s * long * 1.12, -up - step * .22], [s * long * .82, -up - step * .5], [s * .055, -v - step * .8]]
  }).flat()
  return outline([[-.05, .12], ...side(-1), [-.035, -1.03], [.035, -1.03], ...side(1).reverse(), [.05, .12]])
}
/** A disc as scissors make it. */
function disc() {
  const p = new Path2D()
  for (let i = 0; i < 26; i++) { const a = i / 26 * 2 * Math.PI, r = 1 - .025 * Math.abs(Math.sin(i * 5.3)); p.lineTo(Math.cos(a) * r, Math.sin(a) * r) }
  p.closePath()
  return p
}

/** Loose paper shapes. They sway, slide over each other with the pointer and the scrolling, and rise under the pointer. */
export class Cutouts {
  look = 0; lift = 0; x = -999; y = -999
  /** @param shapes [kind, colour, x, y (parts of the canvas), size (part of its shorter side), turn, depth, ...of the frond] */
  constructor(canvas, shapes) {
    this.canvas = canvas
    this.shapes = shapes.map(([kind, fill, x, y, size, turn, depth, ...more], i) => ({ path: kind === 'disc' ? disc() : frond(...more, i + 1), middle: kind === 'disc' ? 0 : .5, fill, x, y, size, turn, depth, up: 0 }))
    this.resize()
  }
  resize() { [this.c, this.w, this.h] = fit(this.canvas, 1.5) }
  draw(t) {
    const { c, w, h } = this, short = Math.min(w, h * 1.1, 1100), ratio = this.canvas.width / w, narrow = w < 760
    c.clearRect(0, 0, w, h)
    this.shapes.forEach((s, i) => {
      // On a phone the words need the middle, so the sun goes to the top and the fronds stay low.
      const size = s.size * short * (narrow && s.middle ? .6 : 1), turn = s.turn + Math.sin(t * .5 + i * 1.9) * .045 * (1 + s.middle)
      const x = s.x * w - this.look * s.depth * 38, y = (narrow && !s.middle ? .06 : s.y) * h - this.lift * s.depth * h * .5
      const mx = x + Math.sin(turn) * size * s.middle, my = y - Math.cos(turn) * size * s.middle
      s.up += (clamp(1.25 - Math.hypot(this.x - mx, this.y - my) / (size * .62)) - s.up) * .09
      c.save()
      c.shadowColor = 'rgb(3 14 9 / .42)'; c.shadowBlur = (9 + s.depth * 12 + s.up * 20) * ratio; c.shadowOffsetY = (4 + s.depth * 7 + s.up * 14) * ratio
      c.translate(x, y - s.up * 8); c.rotate(turn + s.up * .05); c.scale(size * (1 + s.up * .045), size * (1 + s.up * .045))
      c.fillStyle = s.fill; c.fill(s.path); c.restore()
    })
  }
}

const HILLS = [['#cbb9ff', '#7f63d6'], ['#ffc2d9', '#d9517c'], ['#ffd84d', '#e8743a'], ['#35966a', '#1d5f48'], ['#0e3b2e', '#0a241c']]
/** A paper sun going down behind paper hills, at any of its 12 seconds. `look` shifts near hills more than far ones. */
export function scene(c, w, h, t, look = 0) {
  const day = clamp(t / 12), dusk = clamp((day - .25) * 1.5), ratio = c.getTransform().a
  c.fillStyle = colour('#92d5ff', '#ffa487', dusk); c.fillRect(0, 0, w, h)
  c.shadowColor = 'rgb(3 14 9 / .38)'; c.shadowBlur = h * .035 * ratio; c.shadowOffsetY = -h * .004 * ratio
  const x = w * mix(.24, .78, day), y = h * (.62 - .42 * Math.sin(Math.PI * (.22 + day * .72))), r = h * .13
  c.fillStyle = colour('#f4f7f0', '#ff5238', dusk); c.beginPath()
  for (let i = 0; i < 22; i++) { const a = i / 22 * 2 * Math.PI; c.lineTo(x + Math.cos(a) * r, y + Math.sin(a) * r) }
  c.fill()
  HILLS.forEach((both, i) => {
    const near = i / 4, top = h * mix(.5, .87, near), shift = (look * .035 * (near + .15) + t * near * .012)
    c.fillStyle = colour(...both, dusk); c.beginPath(); c.moveTo(-9, h + 40)
    for (let s = 0; s <= 26; s++) { const u = s / 26 + shift; c.lineTo(mix(-9, w + 9, s / 26), top + h * .085 * (Math.sin(u * (5 + i * 1.3) + i * 2.4) + .4 * Math.sin(u * (13 - i) + i))) }
    c.lineTo(w + 9, h + 40); c.fill()
  })
  c.shadowColor = 'transparent'
}
