import { vi } from 'vitest';

/**
 * Spec 0030: jsdom lays nothing out. Pretends the sticky header keeps 64 px at the top of the document
 * (`scroll-padding-top`) and `list`'s top is scrolled up under it; returns the list's recorded `scrollIntoView`.
 * The setup's `afterEach` removes the document's style again.
 */
export function hiddenListTop(list: HTMLElement) {
  document.documentElement.style.scrollPaddingTop = '64px';
  vi.spyOn(list, 'getBoundingClientRect').mockReturnValue(
    DOMRect.fromRect({ y: -300, width: 800, height: 600 }),
  );
  const scrolled = vi.fn();
  list.scrollIntoView = scrolled;
  return scrolled;
}
