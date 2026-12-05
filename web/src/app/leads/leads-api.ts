import { Injectable } from '@angular/core';
import { httpResource } from '@angular/common/http';

export type LeadStatus = 'New' | 'Contacted' | 'Qualified' | 'Booked' | 'Lost';

/** One inbox row; mirrors the API's InboxLead. */
export interface InboxLead {
  id: string;
  fullName: string;
  phone: string;
  email: string;
  serviceInterest: string;
  status: LeadStatus;
  receivedAt: string;
  lastActivityAt: string | null;
}

/** Mirrors the API's InboxResponse. */
export interface InboxResponse {
  items: InboxLead[];
}

@Injectable({ providedIn: 'root' })
export class LeadsApi {
  /** All leads, newest first. Call from an injection context (e.g. a component field). */
  inbox() {
    return httpResource<InboxResponse>(() => '/api/leads');
  }
}
