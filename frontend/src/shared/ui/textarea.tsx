import type { ComponentProps } from 'react';
import { cn } from '@/shared/lib/utils';
import { controlClass } from './input';

export function Textarea({ className, ...props }: ComponentProps<'textarea'>) {
  return <textarea className={cn(controlClass, 'min-h-32 py-2', className)} {...props} />;
}
