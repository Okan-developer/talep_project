import { z } from 'zod';
import { tr } from '@/shared/i18n/tr';
import { textLength } from '@/shared/lib/format';

export const TITLE_MIN = 3;
export const TITLE_MAX = 200;
export const DESCRIPTION_MIN = 10;
export const DESCRIPTION_MAX = 4000;

/** Missing (a disabled select sends nothing) and empty are the same: required. */
const choice = () => z.string({ error: tr.form.required }).min(1, tr.form.required);

function text(minimum: number, maximum: number) {
  return z.string({ error: tr.form.required }).superRefine((value, ctx) => {
    const length = textLength(value);
    const message =
      length === 0
        ? tr.form.required
        : length < minimum
          ? tr.form.tooShort(minimum)
          : length > maximum
            ? tr.form.tooLong(maximum)
            : null;
    if (message) ctx.addIssue({ code: 'custom', message });
  });
}

/**
 * Spec 0004, R-3, for the user's sake only: the server checks the same rules again
 * (docs/security.md, Input & output).
 */
export const newRequestSchema = z.object({
  itUnit: choice(),
  categoryId: choice(),
  priority: choice(),
  title: text(TITLE_MIN, TITLE_MAX),
  description: text(DESCRIPTION_MIN, DESCRIPTION_MAX),
});

export type NewRequestForm = z.infer<typeof newRequestSchema>;
