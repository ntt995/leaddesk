import { Routes } from '@angular/router';
import { LeadInbox } from './leads/lead-inbox/lead-inbox';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'leads' },
  { path: 'leads', component: LeadInbox, title: 'Inbox · LeadDesk' },
];
