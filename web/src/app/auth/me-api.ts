import { Injectable } from '@angular/core';
import { httpResource } from '@angular/common/http';

/** Mirrors the API's CurrentUser (`GET /api/me`). */
export interface CurrentUser {
  id: string;
  displayName: string;
  email: string | null;
}

/** The resource methods must be called from an injection context (e.g. a component field). */
@Injectable({ providedIn: 'root' })
export class MeApi {
  /** The signed-in user; the API creates their record on the first call. */
  me() {
    return httpResource<CurrentUser>(() => '/api/me');
  }
}
