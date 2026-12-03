import { z } from 'zod';
import { tr } from '@/shared/i18n/tr';
import { textLength as length } from '@/shared/lib/format';
import { userSchema } from './userSchema';

export const EMAIL_MAX = 254;

/**
 * Spec 0006, R-2: one `@` with a non-empty part on each side, at least one dot in the domain, no white
 * space — the server's rule (UserFieldRules.IsEmail), checked on the trimmed value.
 */
export function isEmail(value: string): boolean {
  const email = value.trim();
  const at = email.indexOf('@');
  if (at <= 0 || at !== email.lastIndexOf('@') || at === email.length - 1) return false;
  return email.slice(at + 1).includes('.') && ![...email].some(isSpaceOrControl);
}

function isSpaceOrControl(character: string): boolean {
  const code = character.codePointAt(0) ?? 0;
  return /\s/u.test(character) || code < 0x20 || (code >= 0x7f && code <= 0x9f);
}

/** Spec 0006, R-2 / AC-4: the create form — spec 0005's name, department and roles rules plus the e-mail. */
export const createUserSchema = userSchema.extend({
  email: z
    .string()
    .refine((v) => length(v) > 0, tr.form.required)
    .refine((v) => length(v) <= EMAIL_MAX, tr.form.tooLong(EMAIL_MAX))
    .refine(
      (v) => length(v) === 0 || length(v) > EMAIL_MAX || isEmail(v),
      tr.users.create.invalidEmail,
    ),
});

export type CreateUserForm = z.infer<typeof createUserSchema>;
