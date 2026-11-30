import { describe, expect, it } from 'vitest';
import { formatDateTime, textLength } from './format';

describe('formatDateTime (spec 0004, G1)', () => {
  it('shows day.month.year hour:minute in Turkish time', () => {
    expect(formatDateTime('2026-11-30T11:05:00Z')).toBe('30.11.2026 14:05');
  });

  it('pads single digits and uses the 24-hour clock', () => {
    expect(formatDateTime('2026-03-01T21:07:00Z')).toBe('02.03.2026 00:07');
  });
});

describe('textLength (spec 0004, R-3)', () => {
  it('counts Turkish letters as one each and ignores surrounding spaces', () => {
    expect(textLength('  çşğİı  ')).toBe(5);
  });

  it('counts an emoji as one, as the server does', () => {
    expect(textLength('ab😀')).toBe(3);
  });
});
