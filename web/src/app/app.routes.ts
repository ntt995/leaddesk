import { Routes } from '@angular/router';
import { LeadDetails } from './leads/lead-details/lead-details';
import { LeadInbox } from './leads/lead-inbox/lead-inbox';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'leads' },
  { path: 'leads', component: LeadInbox, title: 'Inbox · LeadDesk' },
  { path: 'leads/:id', component: LeadDetails, title: 'Lead · LeadDesk' },
];
