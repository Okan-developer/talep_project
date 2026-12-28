import type { MouseEvent } from 'react';

/**
 * The props of a button whose request runs: marked unavailable (`aria-disabled`) and ignoring presses — no
 * `onClick`, no form submit, no dialog opened by it — but, unlike `disabled`, keeping the focus (spec 0025 S1,
 * spec 0026 S1). `Button pending` uses it; so do the buttons that are not a `Button`.
 */
export function pendingPress<E extends HTMLElement>(
  pending: boolean,
  onClick?: (event: MouseEvent<E>) => void,
) {
  return {
    'aria-disabled': pending || undefined,
    onClick: (event: MouseEvent<E>) => {
      if (pending) {
        event.preventDefault();
        return;
      }
      onClick?.(event);
    },
  };
}
