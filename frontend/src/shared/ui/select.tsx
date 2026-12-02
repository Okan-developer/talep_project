import type { ComponentProps } from 'react';
import { cn } from '@/shared/lib/utils';
import { controlClass } from './input';

/** The native select: keyboard and screen readers work without extra code (spec 0004, AC-15). */
export function Select({ className, ...props }: ComponentProps<'select'>) {
  return <select className={cn(controlClass, 'h-9', className)} {...props} />;
}
