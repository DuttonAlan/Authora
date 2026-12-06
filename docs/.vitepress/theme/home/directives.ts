import type { Directive } from 'vue'

// Motion for the homepage. Without JavaScript, or with reduced motion, everything is simply visible:
// the classes that hide and animate are only added in the browser, after the check.

const prefersReducedMotion = () =>
  typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches

/** The minimal variant of the homepage (pageClass: home-minimal) has no motion at all. */
const isStill = (el?: Element) => prefersReducedMotion() || !!el?.closest('.home-minimal')

/** Fades and lifts an element in the first time it scrolls into view. `v-reveal="2"` staggers it by 2 steps. */
export const reveal: Directive<HTMLElement, number | undefined> = {
  mounted(el, binding) {
    if (isStill(el) || !('IntersectionObserver' in window)) return

    el.style.setProperty('--reveal-delay', `${(binding.value ?? 0) * 90}ms`)
    el.classList.add('reveal')

    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            el.classList.add('is-visible')
            observer.disconnect()
          }
        }
      },
      { rootMargin: '0px 0px -10% 0px' },
    )
    observer.observe(el)
  },
}

/** Lets a soft light follow the pointer across a card: sets --spot-x and --spot-y for its CSS. */
export const spotlight: Directive<HTMLElement> = {
  mounted(el) {
    if (el.closest('.home-minimal')) return
    el.addEventListener('pointermove', (event) => {
      const rect = el.getBoundingClientRect()
      el.style.setProperty('--spot-x', `${event.clientX - rect.left}px`)
      el.style.setProperty('--spot-y', `${event.clientY - rect.top}px`)
    })
  },
}

/** Calls `onVisible` once when the element first scrolls into view (immediately if observers are missing). */
export function whenVisible(el: Element, onVisible: () => void) {
  if (!('IntersectionObserver' in window)) {
    onVisible()
    return () => {}
  }
  const observer = new IntersectionObserver((entries) => {
    if (entries.some((entry) => entry.isIntersecting)) {
      observer.disconnect()
      onVisible()
    }
  })
  observer.observe(el)
  return () => observer.disconnect()
}

export { isStill, prefersReducedMotion }
