import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

const css = readFileSync(resolve(process.cwd(), 'src/styles/theme.css'), 'utf-8');
const shell = readFileSync(resolve(process.cwd(), 'src/app/AppShell.tsx'), 'utf-8');

describe('the sticky header and the document scroll (spec 0030)', () => {
  it("CB-3: the document keeps the header's height and the ring's room free at its top when it scrolls to a focus", () => {
    expect(css).toMatch(/--header-height:\s*3\.5rem;/);
    expect(css).toMatch(
      /html\s*\{[^}]*scroll-padding-top:\s*calc\(var\(--header-height\)\s*\+\s*0\.5rem\);/,
    );
  });

  it('the header takes its height from the same variable', () => {
    expect(shell).toMatch(/<header className="sticky top-0[^"]*\bh-\(--header-height\)/);
  });
});
