import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { Button } from './button';

describe('Button pending (spec 0025)', () => {
  it('stays focusable, is marked unavailable and ignores presses', async () => {
    const user = userEvent.setup();
    const onClick = vi.fn();
    render(
      <Button pending onClick={onClick}>
        Gönderiliyor…
      </Button>,
    );
    const button = screen.getByRole('button', { name: 'Gönderiliyor…' });

    await user.click(button);
    await user.keyboard('{Enter}{ }');

    expect(button).toHaveFocus();
    expect(button).toHaveAttribute('aria-disabled', 'true');
    expect(button).not.toBeDisabled();
    expect(onClick).not.toHaveBeenCalled();
  });

  it('does not submit its form while pending', async () => {
    const user = userEvent.setup();
    const onSubmit = vi.fn((event: React.FormEvent) => event.preventDefault());
    render(
      <form onSubmit={onSubmit}>
        <Button type="submit" pending>
          Atanıyor…
        </Button>
      </form>,
    );

    await user.click(screen.getByRole('button', { name: 'Atanıyor…' }));

    expect(onSubmit).not.toHaveBeenCalled();
  });

  it('without pending, is a plain button', async () => {
    const user = userEvent.setup();
    const onClick = vi.fn();
    render(<Button onClick={onClick}>Gönder</Button>);

    await user.click(screen.getByRole('button', { name: 'Gönder' }));

    expect(screen.getByRole('button', { name: 'Gönder' })).not.toHaveAttribute('aria-disabled');
    expect(onClick).toHaveBeenCalledTimes(1);
  });
});
