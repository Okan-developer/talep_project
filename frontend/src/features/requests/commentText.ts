import { textLength } from '@/shared/lib/format';

/** Spec 0012, R-2: a comment, or a resolution note, is at most 2000 characters after trimming. */
export const COMMENT_MAX = 2000;

/**
 * For the user's sake only — the server checks the same rules again (docs/security.md, Input & output): empty and
 * white space are "empty", more than {@link COMMENT_MAX} characters (as people count them) is "too long".
 */
export function commentProblem(text: string): 'empty' | 'tooLong' | null {
  const length = textLength(text);
  if (length === 0) return 'empty';
  return length > COMMENT_MAX ? 'tooLong' : null;
}
