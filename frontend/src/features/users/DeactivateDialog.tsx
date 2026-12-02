import { CircleAlert, LoaderCircle } from 'lucide-react';
import { useRef, useState } from 'react';
import type { UserDetail } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { AlertDialog, AlertDialogCancel } from '@/shared/ui/alert-dialog';
import { Button } from '@/shared/ui/button';
import { useSetUserActive } from './api';

/**
 * Spec 0005, R-5 and User experience: the "Pasifleştir" / "Etkinleştir" button and its confirmation.
 * One button element for both states, so the focus returns to it after the dialog closes (AC-11).
 */
export function DeactivateDialog({
  user,
  version,
  onDone,
}: {
  user: UserDetail;
  /** The version the edit page was opened with (R-4). */
  version: string;
  onDone: (user: UserDetail) => void;
}) {
  const [open, setOpen] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const setActive = useSetUserActive(user.id);
  const sending = useRef(false);
  const activate = !user.isActive;
  const busy = setActive.isPending;

  const openChange = (next: boolean) => {
    if (busy) return; // the dialog stays while it works (User experience: işleniyor)
    setError(null);
    setOpen(next);
  };

  const confirm = async () => {
    if (sending.current) return; // a second click does nothing (AC-10)
    sending.current = true;
    try {
      const outcome = await setActive.mutateAsync({ activate, version });
      if (outcome.kind === 'saved') {
        setOpen(false);
        onDone(outcome.user);
        return;
      }
      setError(outcome.kind === 'refused' ? outcome.message : tr.users.dialog.error);
    } finally {
      sending.current = false;
    }
  };

  const action = activate ? tr.users.edit.activate : tr.users.edit.deactivate;

  return (
    <AlertDialog
      open={open}
      onOpenChange={openChange}
      title={activate ? tr.users.dialog.activateTitle : tr.users.dialog.deactivateTitle}
      description={
        activate
          ? tr.users.dialog.activateDescription(user.fullName)
          : tr.users.dialog.deactivateDescription(user.fullName)
      }
      trigger={
        <Button type="button" variant="outline">
          {action}
        </Button>
      }
    >
      {error && (
        <p role="alert" className="flex items-start gap-2 text-sm text-danger">
          <CircleAlert aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
          {error}
        </p>
      )}
      <div className="flex flex-wrap justify-end gap-2">
        <AlertDialogCancel asChild>
          <Button type="button" variant="outline" disabled={busy}>
            {tr.users.dialog.cancel}
          </Button>
        </AlertDialogCancel>
        <Button type="button" disabled={busy} onClick={() => void confirm()}>
          {busy && <LoaderCircle aria-hidden="true" className="animate-spin" />}
          {busy ? tr.users.dialog.working : action}
        </Button>
      </div>
    </AlertDialog>
  );
}
