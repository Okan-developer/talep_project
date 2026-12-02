import { z } from 'zod';
import { tr } from '@/shared/i18n/tr';
import { textLength as length } from '@/shared/lib/format';

/** The six role codes in their defined order (docs/domain.md, Roller). */
export const roleCodes = [
  'Requester',
  'DepartmentManager',
  'SoftwareStaff',
  'SystemStaff',
  'ItUnitManager',
  'Admin',
] as const;

export const roleOptions = roleCodes.map((code) => [code, tr.roles[code] ?? code] as const);

/** The Turkish names of <paramref name="roles"/> in the defined order, joined by commas (spec 0005, R-2). */
export function roleNames(roles: readonly string[]): string {
  return [...roles]
    .sort((a, b) => order(a) - order(b))
    .map((role) => tr.roles[role] ?? role)
    .join(', ');
}

function order(role: string) {
  const index = (roleCodes as readonly string[]).indexOf(role);
  return index < 0 ? roleCodes.length : index;
}

/** Spec 0005, R-4 / AC-5: the same rules the server applies (UpdateUserValidator). */
export const userSchema = z.object({
  fullName: z
    .string()
    .refine((v) => length(v) > 0, tr.form.required)
    .refine((v) => length(v) === 0 || length(v) >= 2, tr.form.tooShort(2))
    .refine((v) => length(v) <= 100, tr.form.tooLong(100)),
  departmentId: z.string().min(1, tr.form.required),
  roles: z.array(z.string()).min(1, tr.users.edit.noRole),
});

export type UserForm = z.infer<typeof userSchema>;
