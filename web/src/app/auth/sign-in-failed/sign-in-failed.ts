import { Component, inject } from '@angular/core';
import { OidcSecurityService } from 'angular-auth-oidc-client';

/** Where the OIDC client lands when Keycloak's callback cannot be validated. */
@Component({
  selector: 'app-sign-in-failed',
  templateUrl: './sign-in-failed.html',
})
export class SignInFailed {
  private readonly oidc = inject(OidcSecurityService);

  protected signIn(): void {
    this.oidc.authorize();
  }
}
