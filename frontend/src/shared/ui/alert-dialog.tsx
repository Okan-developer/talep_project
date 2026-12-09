import { AlertDialog as Primitive } from 'radix-ui';
import type { ReactNode } from 'react';

/**
 * A confirmation dialog (spec 0005, AC-11). Radix keeps the focus inside while it is open, Esc closes
 * it, and on close the focus returns to the button that opened it.
 */
export function AlertDialog({
  open,
  onOpenChange,
  trigger,
  title,
  description,
  children,
  onCloseAutoFocus,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  trigger: ReactNode;
  title: string;
  description: string;
  /** The body below the description: an error, then the buttons. */
  children: ReactNode;
  /**
   * Called as the focus is about to return to the opening button; `event.preventDefault()` keeps it from
   * returning, when what the dialog started will put the focus elsewhere (spec 0011, G2).
   */
  onCloseAutoFocus?: (event: Event) => void;
}) {
  return (
    <Primitive.Root open={open} onOpenChange={onOpenChange}>
      <Primitive.Trigger asChild>{trigger}</Primitive.Trigger>
      <Primitive.Portal>
        <Primitive.Overlay className="fixed inset-0 z-40 bg-black/50" />
        <Primitive.Content
          onCloseAutoFocus={onCloseAutoFocus}
          className="fixed top-1/2 left-1/2 z-50 flex w-[calc(100%-2rem)] max-w-md -translate-x-1/2 -translate-y-1/2 flex-col gap-4 rounded-xl border bg-card p-6 text-card-foreground shadow-lg"
        >
          <Primitive.Title className="text-lg font-semibold">{title}</Primitive.Title>
          <Primitive.Description className="text-sm text-muted-foreground">
            {description}
          </Primitive.Description>
          {children}
        </Primitive.Content>
      </Primitive.Portal>
    </Primitive.Root>
  );
}

/** The dialog's cancel button: closes it without doing anything. */
export const AlertDialogCancel = Primitive.Cancel;
