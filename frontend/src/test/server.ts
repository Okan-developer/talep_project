import { http, HttpResponse } from 'msw';
import { setupServer } from 'msw/node';
import type {
  AssignedRequestPage,
  AssignedRequestSummary,
  AuthSession,
  Category,
  CreatedUser,
  CurrentUser,
  DemoUser,
  Department,
  Notification,
  NotificationPage,
  Profile,
  RequestDetail,
  RequestPage,
  RequestSummary,
  SystemStatus,
  UnitAssigneeChoice,
  UnitRequestPage,
  UnitRequestSummary,
  UserDetail,
  UserPage,
  UserSummary,
} from '@/shared/api/client';
import type { Permission } from '@/shared/auth/permissions';

export const healthyStatus: SystemStatus = { api: 'up', database: 'available', departmentCount: 6 };

export const statusUrl = '*/api/system/status';
export const loginUrl = '*/api/auth/login';
export const refreshUrl = '*/api/auth/refresh';
export const logoutUrl = '*/api/auth/logout';
export const demoUsersUrl = '*/api/auth/demo-users';
export const profileUrl = '*/api/auth/profile';
export const passwordUrl = '*/api/auth/password';

/** The profile of the demo requester (spec 0007, AC-3). */
export const requesterProfile: Profile = {
  fullName: 'Talep Sahibi',
  email: 'talep.sahibi@demo.local',
  department: 'Muhasebe',
  roles: ['Requester'],
};

export const categoriesUrl = '*/api/catalog/categories';
export const myRequestsUrl = '*/api/requests/mine';
export const requestsUrl = '*/api/requests';
export const requestUrl = '*/api/requests/:number';
// spec 0010
export const unitRequestsUrl = '*/api/requests/unit';
export const assignableStaffUrl = '*/api/requests/:number/assignable-staff';
export const assignmentUrl = '*/api/requests/:number/assignment';
export const claimUrl = '*/api/requests/:number/claim'; // spec 0020
export const releaseUrl = '*/api/requests/:number/release'; // spec 0023
// spec 0011
export const assignedToMeUrl = '*/api/requests/assigned-to-me';
export const changeStatusUrl = '*/api/requests/:number/status';
export const commentsUrl = '*/api/requests/:number/comments'; // spec 0012
// spec 0015
export const notificationsUrl = '*/api/notifications';
export const unreadCountUrl = '*/api/notifications/unread-count';
export const markReadUrl = '*/api/notifications/:id/read';
export const readAllUrl = '*/api/notifications/read-all';

/**
 * `count` notifications, newest first: "Bildirim 1" is the newest. The first `unread` of them are unread. Kinds
 * go round the six of R-2.
 */
export function notifications(count: number, unread = count): Notification[] {
  const kinds = [
    'assignedToYou',
    'yourRequestAssigned',
    'newRequestInUnit',
    'reassignedAway',
    'yourRequestInProgress',
    'yourRequestCompleted',
  ] as const;
  return Array.from({ length: count }, (_, i) => ({
    id: `n-${i + 1}`,
    kind: kinds[i % kinds.length]!,
    requestNumber: `TLP-2026-${String(i + 1).padStart(6, '0')}`,
    requestTitle: `Bildirim ${i + 1}`,
    actorName: 'Mert Yönetici',
    occurredAt: new Date(Date.UTC(2026, 11, 14, 9, 0) - i * 60_000).toISOString(),
    isRead: i >= unread,
  }));
}

/**
 * A notifications server over `rows` (a getter, so a test can change them): pages them by `pageSize`, counts the
 * unread ones, and marks read on POST. `asked` collects the list queries.
 */
export function notificationsServer(rows: () => Notification[], asked: URLSearchParams[] = []) {
  return [
    http.get(unreadCountUrl, () =>
      HttpResponse.json({ count: rows().filter((n) => !n.isRead).length }),
    ),
    http.get(notificationsUrl, ({ request }) => {
      const query = new URL(request.url).searchParams;
      asked.push(query);
      const page = Number(query.get('page') ?? '1');
      const pageSize = Number(query.get('pageSize') ?? '20');
      const all = rows();
      const body: NotificationPage = {
        items: all.slice((page - 1) * pageSize, page * pageSize),
        page,
        pageSize,
        totalCount: all.length,
      };
      return HttpResponse.json(body);
    }),
    http.post(markReadUrl, ({ params }) => {
      const found = rows().find((n) => n.id === params['id']);
      if (!found) return HttpResponse.json(notificationNotFoundProblem, { status: 404 });
      found.isRead = true;
      return new HttpResponse(null, { status: 204 });
    }),
    http.post(readAllUrl, () => {
      for (const n of rows()) n.isRead = true;
      return new HttpResponse(null, { status: 204 });
    }),
  ];
}

export const notificationNotFoundProblem = {
  status: 404,
  title: 'Bildirim bulunamadı',
  detail: 'Bildirim bulunamadı.',
  code: 'notification_not_found',
};

// spec 0005
export const usersUrl = '*/api/admin/users';
export const userUrl = '*/api/admin/users/:id';
export const departmentsUrl = '*/api/admin/departments';
export const deactivateUrl = '*/api/admin/users/:id/deactivate';
export const activateUrl = '*/api/admin/users/:id/activate';

/** A create's answer (spec 0006): the only response that holds the initial password (R-8). */
export function createdUser(overrides: Partial<CreatedUser> = {}): CreatedUser {
  return {
    id: 'u-new',
    fullName: 'Yeni Kişi',
    email: 'Yeni.Kisi@demo.local',
    initialPassword: 'Ab3dEf7hJk9mNp2q',
    ...overrides,
  };
}

/** The six departments in Turkish order, as the server lists them. */
export const departments: Department[] = [
  { id: 'd-6', name: 'BT Sistem' },
  { id: 'd-5', name: 'BT Yazılım' },
  { id: 'd-3', name: 'Finans' },
  { id: 'd-1', name: 'İnsan Kaynakları' },
  { id: 'd-2', name: 'Muhasebe' },
  { id: 'd-4', name: 'Operasyon' },
];

/** A user as the edit page reads it. */
export function userDetail(overrides: Partial<UserDetail> = {}): UserDetail {
  return {
    id: 'u-1',
    fullName: 'Ayşe Yılmaz',
    email: 'ayse@demo.local',
    departmentId: 'd-2',
    departmentName: 'Muhasebe',
    roles: ['Requester'],
    isActive: true,
    version: 'v1',
    ...overrides,
  };
}

/** <paramref name="count"/> users named "Kullanıcı 01"…, as the list shows them. */
export function userSummaries(count: number): UserSummary[] {
  return Array.from({ length: count }, (_, index) => {
    const n = String(index + 1).padStart(2, '0');
    return {
      id: `u-${n}`,
      fullName: `Kullanıcı ${n}`,
      email: `k${n}@demo.local`,
      departmentId: 'd-2',
      departmentName: 'Muhasebe',
      roles: ['Requester'],
      isActive: true,
    };
  });
}

/** Answers the user list from <paramref name="rows"/>, 20 a page; records each query it was asked. */
export function usersResponse(rows: UserSummary[], asked: URLSearchParams[] = []) {
  return http.get(usersUrl, ({ request }) => {
    const query = new URL(request.url).searchParams;
    asked.push(query);
    const page = Number(query.get('page') ?? '1');
    const body: UserPage = {
      items: rows.slice((page - 1) * 20, page * 20),
      page,
      pageSize: 20,
      totalCount: rows.length,
    };
    return HttpResponse.json(body);
  });
}

/** The seven categories of spec 0004, R-1, as the server lists them. */
export const categories: Category[] = [
  { id: 'c-101', name: 'Hata Bildirimi', itUnit: 'software' },
  { id: 'c-102', name: 'Yeni Geliştirme', itUnit: 'software' },
  { id: 'c-103', name: 'Değişiklik Talebi', itUnit: 'software' },
  { id: 'c-201', name: 'Donanım', itUnit: 'system' },
  { id: 'c-202', name: 'Yetki/Erişim', itUnit: 'system' },
  { id: 'c-203', name: 'Sunucu', itUnit: 'system' },
  { id: 'c-204', name: 'Ağ', itUnit: 'system' },
];

/** A request detail as the server returns it after creation. */
export function requestDetail(overrides: Partial<RequestDetail> = {}): RequestDetail {
  return {
    number: 'TLP-2026-000001',
    title: 'Yazıcı çalışmıyor',
    description: 'Üçüncü kattaki yazıcı kağıt sıkıştırıyor.',
    itUnit: 'software',
    categoryName: 'Hata Bildirimi',
    priority: 'medium',
    status: 'forwardedToUnit',
    createdAt: '2026-11-30T11:05:00Z',
    assignee: null,
    version: 7,
    canAssign: false,
    canClaim: false,
    canStartWork: false,
    canComplete: false,
    canRelease: false,
    canComment: true,
    canWriteInternalNote: false,
    comments: [],
    history: [
      {
        occurredAt: '2026-11-30T11:05:00Z',
        kind: 'created',
        actorName: 'Ayşe Yılmaz',
        status: 'forwardedToUnit',
        assigneeName: null,
        previousAssigneeName: null,
      },
    ],
    ...overrides,
  };
}

/** `count` requests, newest (highest number) first, as rows of "Taleplerim". */
export function summaries(count: number): RequestSummary[] {
  return Array.from({ length: count }, (_, i) => {
    const n = count - i;
    return {
      number: `TLP-2026-${String(n).padStart(6, '0')}`,
      title: `Talep ${n}`,
      itUnit: 'system',
      categoryName: 'Sunucu',
      priority: 'high',
      status: 'forwardedToUnit',
      createdAt: new Date(Date.UTC(2026, 10, 30, 8, n)).toISOString(),
    };
  });
}

/**
 * The rows of `rows` that match a status and a search, as the server filters (spec 0009, R-1 / R-2; spec 0013,
 * R-1 / R-2; spec 0016, R-1 / R-2).
 */
export function filterRequestRows<Row extends { status: string; number: string; title: string }>(
  rows: Row[],
  status: string | null,
  search: string | null,
) {
  const term = (search ?? '').trim().toLocaleLowerCase('tr-TR');
  return rows.filter(
    (row) =>
      (!status || row.status === status) &&
      (!term ||
        row.number.toLocaleLowerCase('tr-TR').includes(term) ||
        row.title.toLocaleLowerCase('tr-TR').includes(term)),
  );
}

/**
 * A server that filters `rows` by status and search and pages them 20 at a time, as the real one does
 * (spec 0004, R-7; spec 0009). `hasAnyRequest` says whether there is any row before the filter. Records
 * each query it was asked in `asked`.
 */
export function myRequestsResponse(rows: RequestSummary[], asked: URLSearchParams[] = []) {
  return http.get(myRequestsUrl, ({ request }) => {
    const params = new URL(request.url).searchParams;
    asked.push(params);
    const page = Number(params.get('page') ?? '1');
    const matching = filterRequestRows(rows, params.get('status'), params.get('search'));
    const body: RequestPage = {
      items: matching.slice((page - 1) * 20, page * 20),
      page,
      pageSize: 20,
      totalCount: matching.length,
      hasAnyRequest: rows.length > 0,
    };
    return HttpResponse.json(body);
  });
}

/** `count` requests of BT Yazılım, newest first, as rows of "Birim Talepleri" (spec 0010, R-3). */
export function unitSummaries(count: number): UnitRequestSummary[] {
  return Array.from({ length: count }, (_, i) => {
    const n = count - i;
    return {
      number: `TLP-2026-${String(n).padStart(6, '0')}`,
      title: `Birim talebi ${n}`,
      categoryName: 'Hata Bildirimi',
      requesterName: 'Rana Talep',
      priority: 'medium',
      status: 'forwardedToUnit',
      assigneeName: null,
      createdAt: new Date(Date.UTC(2026, 10, 30, 8, n)).toISOString(),
    };
  });
}

/**
 * One page of Birim Talepleri as the real server answers `params`: `rows` of the unit filtered by status and
 * search (spec 0016) and by assignee (spec 0017), 20 a page; `unit: null` manages none and gets nothing.
 * `hasAnyInUnit` says whether any row is there before the filter; `assignees` are the choices it answers with.
 * An assignee filter keeps the rows whose assignee has the chosen person's name, or none for "unassigned".
 * Rows carry only a name, so two people of the same name get each other's rows here (the real server matches
 * by id): a test that filters by one of them needs rows only one of them has (review 0017 round 1, I-1).
 */
export function unitPageBody(
  rows: UnitRequestSummary[],
  unit: UnitRequestPage['unit'],
  params: URLSearchParams,
  assignees: UnitAssigneeChoice[] = [],
): UnitRequestPage {
  const page = Number(params.get('page') ?? '1');
  const all = unit === null ? [] : rows;
  const choices = unit === null ? [] : assignees;
  const assignee = params.get('assignee');
  const person = choices.find((choice) => choice.id === assignee);
  const matching = filterRequestRows(all, params.get('status'), params.get('search')).filter(
    (row) =>
      !assignee ||
      (assignee === 'unassigned'
        ? row.assigneeName === null
        : row.assigneeName === person?.fullName),
  );
  return {
    items: matching.slice((page - 1) * 20, page * 20),
    page,
    pageSize: 20,
    totalCount: matching.length,
    unit,
    hasAnyInUnit: all.length > 0,
    assignees: choices,
    scope: unit === null ? null : 'managed',
  };
}

/**
 * A server that answers Birim Talepleri as {@link unitPageBody} does (spec 0010, R-3; spec 0016; spec 0017).
 * Records each query it was asked in `asked`.
 */
export function unitRequestsResponse(
  rows: () => UnitRequestSummary[],
  unit: UnitRequestPage['unit'] = 'software',
  asked: URLSearchParams[] = [],
  assignees: () => UnitAssigneeChoice[] = () => [],
) {
  return http.get(unitRequestsUrl, ({ request }) => {
    const params = new URL(request.url).searchParams;
    asked.push(params);
    return HttpResponse.json(unitPageBody(rows(), unit, params, assignees()));
  });
}

/**
 * The staff's forwarded view of Birim Talepleri as the real server answers it (spec 0018, R-3): `rows` are what
 * waits in their units, searched only — a status or an assignee is not applied (G3). Records each query in `asked`.
 */
export function forwardedRequestsResponse(
  rows: () => UnitRequestSummary[],
  asked: URLSearchParams[] = [],
) {
  return http.get(unitRequestsUrl, ({ request }) => {
    const params = new URL(request.url).searchParams;
    asked.push(params);
    const page = Number(params.get('page') ?? '1');
    const all = rows();
    const matching = filterRequestRows(all, null, params.get('search'));
    const body: UnitRequestPage = {
      items: matching.slice((page - 1) * 20, page * 20),
      page,
      pageSize: 20,
      totalCount: matching.length,
      unit: null,
      hasAnyInUnit: all.length > 0,
      assignees: [],
      scope: 'forwarded',
    };
    return HttpResponse.json(body);
  });
}

/** `count` requests assigned to the user, newest first, as rows of "Bana Atanan İşler" (spec 0011, R-1). */
export function assignedSummaries(count: number): AssignedRequestSummary[] {
  return Array.from({ length: count }, (_, i) => {
    const n = count - i;
    return {
      number: `TLP-2026-${String(n).padStart(6, '0')}`,
      title: `Atanan talep ${n}`,
      categoryName: 'Hata Bildirimi',
      requesterName: 'Rana Talep',
      priority: 'medium',
      status: 'assigned',
      createdAt: new Date(Date.UTC(2026, 10, 30, 8, n)).toISOString(),
    };
  });
}

/**
 * A server that filters the user's assigned `rows` by status and search and pages them 20 at a time (spec 0011,
 * R-1; spec 0013). `hasAnyAssigned` says whether any row is there before the filter. Records each query it was
 * asked in `asked`.
 */
export function assignedToMeResponse(
  rows: () => AssignedRequestSummary[],
  asked: URLSearchParams[] = [],
) {
  return http.get(assignedToMeUrl, ({ request }) => {
    const params = new URL(request.url).searchParams;
    asked.push(params);
    const page = Number(params.get('page') ?? '1');
    const all = rows();
    const matching = filterRequestRows(all, params.get('status'), params.get('search'));
    const body: AssignedRequestPage = {
      items: matching.slice((page - 1) * 20, page * 20),
      page,
      pageSize: 20,
      totalCount: matching.length,
      hasAnyAssigned: all.length > 0,
    };
    return HttpResponse.json(body);
  });
}

export const requestNotFoundProblem = {
  status: 404,
  title: 'Talep bulunamadı',
  detail: 'Talep bulunamadı.',
  code: 'request_not_found',
};

export function statusResponse(status: SystemStatus) {
  return http.get(statusUrl, () => HttpResponse.json(status));
}

/** What the backend's role → permission map grants (spec 0002, R-11 table). */
const rolePermissions: Record<string, Permission[]> = {
  Requester: [],
  DepartmentManager: ['approvals.view'],
  SoftwareStaff: ['requests.view_unit', 'assignments.view_own'], // spec 0018, R-2
  SystemStaff: ['requests.view_unit', 'assignments.view_own'],
  ItUnitManager: [
    'approvals.view',
    'requests.view_unit',
    'assignments.view_own',
    'requests.view_all',
    'reports.view',
  ],
  Admin: [
    'approvals.view',
    'requests.view_unit',
    'requests.view_all',
    'reports.view',
    'admin.users',
    'admin.categories',
    'admin.workflows',
    'admin.settings',
  ],
};

/** The seven demo users of spec 0002, R-2. */
export const demoUsers: DemoUser[] = [
  {
    fullName: 'Talep Sahibi',
    email: 'talep.sahibi@demo.local',
    roles: ['Requester'],
    password: 'Demo.2026!',
  },
  {
    fullName: 'Birim Yöneticisi',
    email: 'birim.yoneticisi@demo.local',
    roles: ['DepartmentManager'],
    password: 'Demo.2026!',
  },
  {
    fullName: 'BT Yazılım Personeli',
    email: 'bt.yazilim@demo.local',
    roles: ['SoftwareStaff'],
    password: 'Demo.2026!',
  },
  {
    fullName: 'BT Sistem Personeli',
    email: 'bt.sistem@demo.local',
    roles: ['SystemStaff'],
    password: 'Demo.2026!',
  },
  {
    fullName: 'BT Yazılım Birim Yöneticisi',
    email: 'bt.yazilim.yonetici@demo.local',
    roles: ['ItUnitManager'],
    password: 'Demo.2026!',
  },
  {
    fullName: 'BT Sistem Birim Yöneticisi',
    email: 'bt.sistem.yonetici@demo.local',
    roles: ['ItUnitManager'],
    password: 'Demo.2026!',
  },
  {
    fullName: 'Sistem Yöneticisi',
    email: 'admin@demo.local',
    roles: ['Admin'],
    password: 'Demo.2026!',
  },
];

export function userWith(roles: string[], fullName = 'Sistem Yöneticisi'): CurrentUser {
  const granted = new Set(roles.flatMap((role) => rolePermissions[role] ?? []));
  const order = Object.values(rolePermissions).flat();
  return {
    id: '019ab000-0000-7000-8000-0000000000ff',
    fullName,
    email: 'kullanici@demo.local',
    roles,
    permissions: [...new Set(order)].filter((p) => granted.has(p)),
    mustChangePassword: false,
  };
}

/** A user created by an administrator who has not yet changed the initial password (spec 0006, R-6). */
export function pendingUserWith(roles: string[], fullName = 'Yeni Kişi'): CurrentUser {
  return { ...userWith(roles, fullName), mustChangePassword: true };
}

export const adminUser = userWith(['Admin']);

let tokenCounter = 0;

/** A session body as login and refresh return it; the access token is valid for 15 minutes. */
export function sessionFor(user: CurrentUser, now = Date.now()): AuthSession {
  tokenCounter += 1;
  return {
    accessToken: `token-${tokenCounter}`,
    expiresAt: new Date(now + 15 * 60_000).toISOString(),
    user,
  };
}

export const sessionExpiredProblem = {
  status: 401,
  title: 'Oturum sona erdi',
  detail: 'Oturumunuz sona erdi. Lütfen tekrar giriş yapın.',
  code: 'session_expired',
};

export function refreshFails() {
  return http.post(refreshUrl, () =>
    HttpResponse.json(sessionExpiredProblem, {
      status: 401,
      headers: { 'Content-Type': 'application/problem+json' },
    }),
  );
}

export function refreshReturns(user: CurrentUser) {
  return http.post(refreshUrl, () => HttpResponse.json(sessionFor(user)));
}

/** API stub shaped by the generated contract types (docs/testing.md, Frameworks & layout). */
export const server = setupServer(
  statusResponse(healthyStatus),
  refreshFails(),
  http.post(logoutUrl, () => new HttpResponse(null, { status: 204 })),
  http.get(demoUsersUrl, () => new HttpResponse(null, { status: 404 })),
  http.get(categoriesUrl, () => HttpResponse.json(categories)),
  myRequestsResponse([]),
  http.get(departmentsUrl, () => HttpResponse.json(departments)),
  usersResponse([]),
  http.get(profileUrl, () => HttpResponse.json(requesterProfile)),
  // spec 0015: the bell asks on every screen; by default the user has no notification
  ...notificationsServer(() => []),
);
