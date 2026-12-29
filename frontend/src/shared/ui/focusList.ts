/**
 * Spec 0030 (B-23): moves the focus to a list a page change replaced, and shows the list's top below the sticky
 * header. The browser's own scroll on focus moves only as far as it must, which leaves the top under the header
 * or, for a list taller than the screen, off it; so the focus does not scroll and the list is brought to its top
 * here, with the document's `scroll-padding-top` (theme.css) keeping the header's room free. A list whose top is
 * already visible is not moved, so a short page keeps its title and filters in view (S1, G1). No animation (G3).
 */
export function focusListTop(list: HTMLElement | null) {
  if (!list) return;
  const headerRoom = parseFloat(getComputedStyle(document.documentElement).scrollPaddingTop) || 0;
  const hidden = list.getBoundingClientRect().top < headerRoom;
  list.focus({ preventScroll: true });
  if (hidden) list.scrollIntoView({ block: 'start' });
}
