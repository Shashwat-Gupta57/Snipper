// Every picture on the site is drawn here: the flowing paths, and the landscape used as wallpaper and as the video.
export const still = matchMedia('(prefers-reduced-motion: reduce)').matches
export const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v))
export const mix = (a, b, k) => a + (b - a) * k
const colour = (a, b, k, alpha = 1) => `rgb(${a.map((v, i) => Math.round(mix(v, b[i], k))).join(' ')} / ${alpha})`
const DEEP = [10, 95, 196], SKY = [76, 194, 255], CORAL = [255, 90, 82], PEACH = [255, 190, 130]

/** Fits a canvas's pixels to its size on the page and returns its context, in CSS pixels. */
export function fit(canvas, most = 2) {
  const { clientWidth: w, clientHeight: h } = canvas, ratio = Math.min(devicePixelRatio, most), c = canvas.getContext('2d')
  const W = Math.round(w * ratio), H = Math.round(h * ratio)
  if (canvas.width !== W || canvas.height !== H) { canvas.width = W; canvas.height = H }
  c.setTransform(ratio, 0, 0, ratio, 0, 0)
  return [c, w, h]
}

/** Two silk ribbons of thin lines that twist, bend away from the pointer, and carry light along some of the lines. */
export class Ribbons {
  heat = 0; alpha = 1; lift = 0; x = -999; y = -999
  constructor(canvas) { this.canvas = canvas; this.resize() }
  resize() { [this.c, this.w, this.h] = fit(this.canvas, 1.5) }
  draw(t) {
    const { c, w, h, heat } = this
    c.clearRect(0, 0, w, h)
    if (this.alpha < .01) return
    this.ribbon(t, 46, .70, .42, 0, heat, this.alpha)
    this.ribbon(t * .8 + 40, 22, .86, .30, 2.1, clamp(heat + .35), this.alpha * .8)
    c.globalAlpha = 1
  }
  ribbon(t, count, middle, spread, phase, heat, alpha) {
    const { c, w, h } = this, steps = Math.round(clamp(w / 26, 26, 64)), g = c.createLinearGradient(0, 0, w, 0)
    g.addColorStop(0, colour(SKY, PEACH, heat, .05)); g.addColorStop(.3, colour(SKY, PEACH, heat))
    g.addColorStop(.72, colour(DEEP, CORAL, heat)); g.addColorStop(1, colour(SKY, CORAL, clamp(heat + .3)))
    c.strokeStyle = g
    // The shape is the same for all lines, so it is worked out once.
    const xs = [], mid = [], wide = [], bend = []
    for (let s = 0; s <= steps; s++) {
      const u = s / steps, x = u * (w + 40) - 20
      xs.push(x)
      mid.push(h * (middle - u * .22 + .10 * Math.sin(u * 4.2 + t * .22 + phase) - this.lift))
      wide.push(h * spread * Math.sin(u * 4.6 + t * .17 + phase * 1.7) * (.45 + u * .75))
      bend.push(26 * t * .05 + u * 7 + phase)
    }
    for (let i = 0; i < count; i++) {
      const k = i / (count - 1) - .5, light = i % 9 === 4
      c.globalAlpha = alpha * (light ? .95 : .2 + .34 * Math.abs(k) * 2)
      c.lineWidth = light ? 1.6 : 1
      c.beginPath()
      let px, py
      for (let s = 0; s <= steps; s++) {
        const x = xs[s]; let y = mid[s] + k * wide[s] + 9 * Math.sin(bend[s] + k * 5)
        // Less the closer a line is to the pointer's height, so that lines keep their order and never kink.
        const dx = x - this.x, dy = y - this.y
        y += dy * .9 * Math.exp(-(dx * dx + dy * dy) / 30000)
        if (s) c.quadraticCurveTo(px, py, (px + x) / 2, (py + y) / 2); else c.moveTo(x, y)
        px = x; py = y
      }
      if (light) { c.setLineDash([w * .16, w * .9]); c.lineDashOffset = -(t * 70 + i * 311) % (w * 1.06) }
      c.stroke()
      if (light) { c.setLineDash([]) }
    }
  }
}

/** A sun going down behind hills, at any of its 12 seconds. `look` shifts near hills more than far ones. */
export function scene(c, w, h, t, look = 0) {
  const day = clamp(t / 12), dusk = clamp((day - .25) * 1.5)
  const sky = c.createLinearGradient(0, 0, 0, h)
  sky.addColorStop(0, colour(DEEP, [28, 20, 74], dusk)); sky.addColorStop(.45, colour(SKY, [226, 84, 110], dusk)); sky.addColorStop(.8, colour([214, 241, 255], [255, 196, 140], dusk))
  c.fillStyle = sky; c.fillRect(0, 0, w, h)
  const x = w * mix(.24, .78, day), y = h * (.62 - .42 * Math.sin(Math.PI * (.22 + day * .72))), r = h * .105
  const glow = c.createRadialGradient(x, y, 0, x, y, r * 5)
  glow.addColorStop(0, 'rgb(255 244 214 / .7)'); glow.addColorStop(.3, 'rgb(255 244 214 / .34)'); glow.addColorStop(.65, 'rgb(255 244 214 / .08)'); glow.addColorStop(1, 'rgb(255 244 214 / 0)')
  c.fillStyle = glow; c.fillRect(0, 0, w, h)
  c.fillStyle = colour([255, 252, 240], CORAL, dusk * .75); c.beginPath(); c.arc(x, y, r, 0, 7); c.fill()
  for (let i = 0; i < 5; i++) {
    const near = i / 4, top = h * mix(.52, .86, near), shift = look * w * .035 * (near + .15) + t * near * w * .012
    c.fillStyle = colour([112, 190, 236], [168, 74, 122], dusk).replace(/rgb\((\d+) (\d+) (\d+)/, (_, a, b, d) => `rgb(${a * (1 - near * .88) | 0} ${b * (1 - near * .82) | 0} ${mix(+d, 44, near) | 0}`)
    c.beginPath(); c.moveTo(0, h)
    for (let s = 0; s <= 40; s++) {
      const u = (s / 40 * w + shift) / w
      c.lineTo(s / 40 * w, top + h * .075 * (Math.sin(u * (5 + i * 1.3) + i * 2.4) + .45 * Math.sin(u * (13 - i) + i)))
    }
    c.lineTo(w, h); c.fill()
  }
}
