import { tr } from '@/shared/i18n/tr';
import { textLength } from '@/shared/lib/format';
import { cn } from '@/shared/lib/utils';
import { COMMENT_MAX } from './commentText';

/**
 * Spec 0012, R-2 / R-7 (G2, G4): "x / 2000" under a comment or a resolution note, counted as the server counts
 * (trimmed, by character); over the limit it turns to the error colour. The control names it in
 * `aria-describedby`, so it is read with the field, not on every key press.
 */
export function CharacterCount({ id, text }: { id: string; text: string }) {
  const length = textLength(text);
  return (
    <p
      id={id}
      className={cn('text-xs text-muted-foreground', length > COMMENT_MAX && 'text-danger')}
    >
      {tr.requests.comments.count(length, COMMENT_MAX)}
    </p>
  );
}
