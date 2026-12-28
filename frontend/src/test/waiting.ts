import { expect } from 'vitest';

/**
 * A button whose request runs: marked unavailable, not `disabled` (jsdom keeps the focus on a disabled button, so
 * this is asserted too) and, when `focused`, holding the focus (spec 0025 S1, spec 0026).
 */
export function expectWaiting(button: HTMLElement, { focused = true } = {}) {
  expect(button).toHaveAttribute('aria-disabled', 'true');
  expect(button).not.toBeDisabled();
  if (focused) expect(button).toHaveFocus();
}

/** A button that can be used: neither `disabled` nor marked unavailable. */
export function expectUsable(button: HTMLElement) {
  expect(button).toBeEnabled();
  expect(button).not.toHaveAttribute('aria-disabled');
}
