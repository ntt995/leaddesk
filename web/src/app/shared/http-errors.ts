import { HttpErrorResponse } from '@angular/common/http';

/** The API refused the request because the signed-in user lacks the permission. */
export function isForbidden(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 403;
}
