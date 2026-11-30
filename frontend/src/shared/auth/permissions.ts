import type { components } from '@/shared/api/schema';

/**
 * A permission name, generated from the API contract (spec 0003): the backend publishes its permission
 * list there, so a name the backend no longer has fails the typecheck instead of hiding a menu item.
 */
export type Permission = components['schemas']['Permission'];
