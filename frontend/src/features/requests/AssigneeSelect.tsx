import type { UnitAssigneeChoice } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';
import { Select } from '@/shared/ui/select';
import { UNASSIGNED } from './listFilters';

const texts = tr.requests.filters;

/**
 * Spec 0017, R-1 / R-2: Birim Talepleri's "Atanan" choice, with a visible label. "Tümü", "Atanmamış", then the
 * people in the server's order (Turkish alphabetical, then by e-mail); the e-mail is shown only to tell apart people
 * of the same name, and a person who can no longer be assigned says so.
 */
export function AssigneeSelect({
  id,
  value,
  choices,
  onChange,
}: {
  id: string;
  value: string;
  choices: readonly UnitAssigneeChoice[];
  onChange: (assignee: string) => void;
}) {
  const namesake = new Map<string, number>();
  for (const choice of choices)
    namesake.set(choice.fullName, (namesake.get(choice.fullName) ?? 0) + 1);

  return (
    <div className="flex flex-col gap-1.5">
      <label htmlFor={id} className="text-sm font-medium">
        {texts.assignee}
      </label>
      <Select id={id} value={value} onChange={(event) => onChange(event.target.value)}>
        <option value="">{texts.anyAssignee}</option>
        <option value={UNASSIGNED}>{texts.unassignedOption}</option>
        {choices.map((choice) => {
          const name =
            (namesake.get(choice.fullName) ?? 0) > 1
              ? `${choice.fullName} (${choice.email})`
              : choice.fullName;
          return (
            <option key={choice.id} value={choice.id.toLowerCase()}>
              {choice.canAssign ? name : `${name} ${texts.cannotAssign}`}
            </option>
          );
        })}
      </Select>
    </div>
  );
}
