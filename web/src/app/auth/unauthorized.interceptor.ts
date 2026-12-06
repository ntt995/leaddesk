import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { catchError, throwError } from 'rxjs';

/** Session-storage key holding when sign-in was last started automatically. */
export const AUTO_SIGN_IN_KEY = 'leaddesk.autoSignInAt';

/** A new automatic sign-in within this window would mean the API keeps rejecting fresh tokens. */
const AUTO_SIGN_IN_COOLDOWN_MS = 60_000;

/**
 * Starts sign-in at most once, however many requests come back 401 together, and not again
 * within a minute across page loads, so a token the API keeps rejecting cannot cause a
 * redirect loop. The view keeps showing its error state instead.
 */
@Injectable({ providedIn: 'root' })
export class SignInAgain {
  private readonly oidc = inject(OidcSecurityService);
  private started = false;

  start(): void {
    if (this.started) return;
    this.started = true;
    const last = Number(sessionStorage.getItem(AUTO_SIGN_IN_KEY));
    if (last && Date.now() - last < AUTO_SIGN_IN_COOLDOWN_MS) return;
    sessionStorage.setItem(AUTO_SIGN_IN_KEY, String(Date.now()));
    this.oidc.authorize();
  }
}

const isApi = (url: string) => url === '/api' || url.startsWith('/api/');

/**
 * The API said the session is gone (expired or revoked): go back to Keycloak sign-in.
 * The error still reaches the view, which shows its error state until the redirect.
 */
export const unauthorizedInterceptor: HttpInterceptorFn = (request, next) => {
  const signIn = inject(SignInAgain);
  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && isApi(request.url)) {
        signIn.start();
      }
      return throwError(() => error);
    }),
  );
};
