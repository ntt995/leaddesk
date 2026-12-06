import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { UserChip } from './auth/user-chip/user-chip';

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive, UserChip],
  selector: 'app-root',
  templateUrl: './app.html',
})
export class App {
  /** The user chip calls /api/me, so it only renders once signed in. */
  protected readonly authenticated = inject(OidcSecurityService).authenticated;
}
