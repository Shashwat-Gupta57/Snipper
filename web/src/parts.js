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
