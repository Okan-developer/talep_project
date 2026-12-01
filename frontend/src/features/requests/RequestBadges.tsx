import type { Priority, RequestStatus } from '@/shared/api/client';
import { tr } from '@/shared/i18n/tr';

/** Status and priority as text: readable without colour (spec 0001 contrast rule). */
export function StatusText({ status }: { status: RequestStatus }) {
  return <span className="whitespace-nowrap">{tr.requests.statuses[status]}</span>;
}

export function PriorityText({ priority }: { priority: Priority }) {
  return <span className="whitespace-nowrap">{tr.requests.priorities[priority]}</span>;
}
