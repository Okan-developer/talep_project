import { z } from 'zod';
import { tr } from '@/shared/i18n/tr';

export const PASSWORD_MIN = 10;
export const PASSWORD_MAX = 128;

const segmenter = new Intl.Segmenter('tr', { granularity: 'grapheme' });

/**
 * Characters as people see them (spec 0007, R-4, G2): nothing is trimmed, a space counts, a Turkish
 * letter is one — typed precomposed or decomposed. The server counts the same way.
 */
export function passwordLength(password: string): number {
  return [...segmenter.segment(password)].length;
}

const required = () => z.string({ error: tr.form.required }).min(1, tr.form.required);

/**
 * Spec 0007, R-4, for the user's sake only: the server checks the same rules again
 * (docs/security.md, Input & output). "Same as the current password" is the server's to say, after
 * it has proven the current one.
 */
export const changePasswordSchema = z
  .object({
    currentPassword: required(),
    newPassword: z.string({ error: tr.form.required }).superRefine((value, ctx) => {
      const length = passwordLength(value);
      const message =
        length === 0
          ? tr.form.required
          : value.trim() === ''
            ? tr.profile.onlySpaces
            : length < PASSWORD_MIN
              ? tr.form.tooShort(PASSWORD_MIN)
              : length > PASSWORD_MAX
                ? tr.form.tooLong(PASSWORD_MAX)
                : null;
      if (message) ctx.addIssue({ code: 'custom', message });
    }),
    newPasswordConfirmation: required(),
  })
  .superRefine((form, ctx) => {
    if (form.newPasswordConfirmation !== '' && form.newPasswordConfirmation !== form.newPassword) {
      ctx.addIssue({
        code: 'custom',
        path: ['newPasswordConfirmation'],
        message: tr.profile.mismatch,
      });
    }
  });

export type ChangePasswordForm = z.infer<typeof changePasswordSchema>;
