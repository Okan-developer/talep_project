import type { ComponentProps } from 'react';
import { cn } from '@/shared/lib/utils';

/**
 * A checkbox with its visible label (spec 0005, AC-11). The native input: Space toggles it, screen
 * readers know it, and a click on the label toggles it too, without extra code. Its focus indicator is the shared
 * one (theme.css `:focus-visible`): a ring 2 px apart from the box, so it does not melt into a checked box's fill
 * (spec 0031, B-21).
 */
export function Checkbox({
  id,
  label,
  className,
  ...props
}: Omit<ComponentProps<'input'>, 'type'> & { id: string; label: string }) {
  return (
    <div className={cn('flex items-center gap-2', className)}>
      <input
        id={id}
        type="checkbox"
        className="size-4 shrink-0 rounded-sm border accent-primary disabled:cursor-not-allowed disabled:opacity-60"
        {...props}
      />
      <label htmlFor={id} className="text-sm">
        {label}
      </label>
    </div>
  );
}
