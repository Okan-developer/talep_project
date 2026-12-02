import type { ComponentProps } from 'react';
import { cn } from '@/shared/lib/utils';

/**
 * A checkbox with its visible label (spec 0005, AC-11). The native input: Space toggles it, screen
 * readers know it, and a click on the label toggles it too, without extra code.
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
        className="size-4 shrink-0 rounded-sm border accent-primary outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-60"
        {...props}
      />
      <label htmlFor={id} className="text-sm">
        {label}
      </label>
    </div>
  );
}
