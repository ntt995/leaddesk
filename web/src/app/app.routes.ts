import { Routes } from '@angular/router';
import { autoLoginPartialRoutesGuard } from 'angular-auth-oidc-client';
import { SignInFailed } from './auth/sign-in-failed/sign-in-failed';
import { LeadDetails } from './leads/lead-details/lead-details';
import { LeadInbox } from './leads/lead-inbox/lead-inbox';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'leads' },
  // Signed out → Keycloak sign-in → back to the requested page.
  {
    path: 'leads',
    component: LeadInbox,
    title: 'Inbox · LeadDesk',
    canActivate: [autoLoginPartialRoutesGuard],
  },
  {
    path: 'leads/:id',
    component: LeadDetails,
    title: 'Lead · LeadDesk',
    canActivate: [autoLoginPartialRoutesGuard],
  },
  // Not guarded: the user is signed out here, and the guard would redirect straight back.
  { path: 'sign-in-failed', component: SignInFailed, title: 'Sign-in failed · LeadDesk' },
];
