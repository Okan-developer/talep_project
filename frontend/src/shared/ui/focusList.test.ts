import { afterEach, describe, expect, it, vi } from 'vitest';
import { focusListTop } from './focusList';

function listAt(top: number) {
  const list = document.createElement('ul');
  list.tabIndex = -1;
  document.body.append(list);
  vi.spyOn(list, 'getBoundingClientRect').mockReturnValue(
    DOMRect.fromRect({ y: top, width: 800, height: 600 }),
  );
  const scrolled = vi.fn();
  list.scrollIntoView = scrolled;
  const focus = vi.spyOn(list, 'focus');
  return { list, scrolled, focus };
}

describe('focusListTop (spec 0030)', () => {
  afterEach(() => document.body.replaceChildren());

  it('CB-1: a list whose top is under the sticky header gets the focus without the browser scroll, then shows its top', () => {
    document.documentElement.style.scrollPaddingTop = '64px';
    const { list, scrolled, focus } = listAt(10);

    focusListTop(list);

    expect(list).toHaveFocus();
    expect(focus).toHaveBeenCalledWith({ preventScroll: true });
    expect(scrolled).toHaveBeenCalledExactlyOnceWith({ block: 'start' });
  });

  it('CB-2: a list taller than the screen and scrolled past its top shows its top, not its end', () => {
    document.documentElement.style.scrollPaddingTop = '64px';
    const { list, scrolled } = listAt(-835);

    focusListTop(list);

    expect(scrolled).toHaveBeenCalledExactlyOnceWith({ block: 'start' });
  });

  it("PB-2: does not scroll when the list's top is visible, also exactly at the header's edge", () => {
    document.documentElement.style.scrollPaddingTop = '64px';
    for (const top of [64, 300]) {
      const { list, scrolled } = listAt(top);

      focusListTop(list);

      expect(list).toHaveFocus();
      expect(scrolled).not.toHaveBeenCalled();
    }
  });

  it('does nothing without a list', () => {
    expect(() => focusListTop(null)).not.toThrow();
  });
});
