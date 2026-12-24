export const icon = (button, name) => button.querySelector('use').setAttribute('href', `#i-${name}`)

/** Sliding choices, like the ones in Snipper's settings. */
export function segmented(box, choices, now, change) {
  const thumb = document.createElement('i')
  box.append(thumb, ...choices.map(text => {
    const label = document.createElement('label'), input = document.createElement('input')
    Object.assign(input, { type: 'radio', name: box.id, value: text, checked: text === now })
    input.onchange = () => { place(); change(text) }
    label.append(input, text)
    return label
  }))
  const place = () => {
    const l = box.querySelector(':checked').parentElement
    thumb.style.width = l.offsetWidth + 'px'; thumb.style.transform = `translateX(${l.offsetLeft}px)`
  }
  new ResizeObserver(place).observe(box)
}

// The springs of Snipper.App/Motion.cs, as CSS easing curves.
function spring(seconds, bounce) {
  const omega = 2 * Math.PI / seconds, zeta = 1 - bounce, damped = omega * Math.sqrt(1 - zeta * zeta)
  return `linear(${Array.from({ length: 41 }, (_, i) => {
    const t = i / 40 * seconds * 1.6
    return i === 40 ? 1 : (1 - Math.exp(-zeta * omega * t) * (Math.cos(damped * t) + zeta * omega / damped * Math.sin(damped * t))).toFixed(4)
  })})`
}
export function springs() {
  if (!CSS.supports('transition-timing-function', 'linear(0, 1)')) return
  document.documentElement.style.setProperty('--open', spring(.42, .28))
  document.documentElement.style.setProperty('--glide', spring(.36, .14))
}

/** Headings are cut through the middle by style.css, which needs their words a second time. */
export function slice(headings) {
  for (const h of headings) { for (const l of h.querySelectorAll('.ln')) l.dataset.t = l.textContent; h.classList.add('sliced') }
}
