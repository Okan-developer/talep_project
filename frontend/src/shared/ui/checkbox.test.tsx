import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it } from 'vitest';
import { Checkbox } from './checkbox';

const css = readFileSync(resolve(process.cwd(), 'src/styles/theme.css'), 'utf-8');

function Toggle() {
  const [checked, setChecked] = useState(true);
  return (
    <Checkbox
      id="note"
      label="Dahili not"
      checked={checked}
      onChange={(event) => setChecked(event.target.checked)}
    />
  );
}

describe('Checkbox focus indicator (spec 0031, B-21)', () => {
  it('CB-1 (spec 0031): the checkbox leaves the shared focus indicator on', () => {
    render(<Toggle />);
    const box = screen.getByRole('checkbox', { name: 'Dahili not' });

    // A ring of its own sat on the box in the fill's colour; the shared outline stands 2 px apart (S1)
    expect(box.className).not.toMatch(/\boutline-none\b/);
    expect(box.className).not.toMatch(/\bring-/);
  });

  it('CB-2 (spec 0031): the shared indicator keeps a 2 px gap', () => {
    expect(css).toMatch(
      /:focus-visible\s*\{\s*outline:\s*2px solid var\(--ring\);\s*outline-offset:\s*2px;\s*\}/,
    );
  });

  it('PB-1 (spec 0031): Space and a click on the label toggle it; its name is the label', async () => {
    const user = userEvent.setup();
    render(<Toggle />);
    const box = screen.getByRole('checkbox', { name: 'Dahili not' });
    expect(box).toBeChecked();

    box.focus();
    await user.keyboard(' ');
    expect(box).not.toBeChecked();

    await user.click(screen.getByText('Dahili not'));
    expect(box).toBeChecked();
  });
});
