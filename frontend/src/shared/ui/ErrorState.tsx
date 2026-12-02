import { CircleAlert, RefreshCw } from 'lucide-react';
import type { Ref } from 'react';
import { Button } from './button';

export function ErrorState({
  message,
  retryLabel,
  onRetry,
  retryRef,
}: {
  message: string;
  retryLabel: string;
  onRetry: () => void;
  /** Lets a screen move the focus to the retry button when the error replaces what had the focus. */
  retryRef?: Ref<HTMLButtonElement>;
}) {
  return (
    <div role="alert" className="flex flex-col items-start gap-3">
      <p className="flex items-center gap-2 text-sm text-danger">
        <CircleAlert aria-hidden="true" className="size-4" />
        {message}
      </p>
      <Button ref={retryRef} variant="outline" size="sm" onClick={onRetry}>
        <RefreshCw aria-hidden="true" />
        {retryLabel}
      </Button>
    </div>
  );
}
