import { Injectable } from '@angular/core';
import { httpResource } from '@angular/common/http';

/** Mirrors the API's permission strings (`Permissions` in the Api project). */
export type Permission = 'leads:read' | 'activities:log' | 'leads:change-status';

/** Mirrors the API's MeResponse (`GET /api/me`). */
export interface CurrentUser {
  id: string;
  displayName: string;
  email: string | null;
  permissions: Permission[];
}

/**
 * The signed-in user, fetched once and shared. Inject it only where the user is signed in
 * (guarded routes, or behind the header's signed-in check): creating it requests /api/me.
 */
@Injectable({ providedIn: 'root' })
export class CurrentUserStore {
  readonly me = httpResource<CurrentUser>(() => '/api/me');

  /** False until /api/me has loaded. UX only: the API still decides with 403. */
  can(permission: Permission): boolean {
    return this.me.hasValue() && this.me.value().permissions.includes(permission);
  }
}
