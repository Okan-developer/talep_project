/**
 * A `hold` for the MSW scenes that lets answers through until `close()`; from then on they wait until `open()`.
 * A retry can then be held while its first try fails at once (spec 0025, CB-3).
 */
export function gate() {
  let waiting: Promise<void> | undefined;
  let release = () => {};
  const hold = {
    then(resolve: () => void) {
      if (waiting) void waiting.then(resolve);
      else resolve();
    },
  } as unknown as Promise<void>;
  return {
    hold,
    close() {
      waiting = new Promise<void>((resolve) => (release = resolve));
    },
    open() {
      release();
      waiting = undefined;
    },
  };
}
