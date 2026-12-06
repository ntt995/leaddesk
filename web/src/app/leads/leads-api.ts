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

/** Mirrors the API's LeadDetails. */
export interface LeadDetails {
  id: string;
  externalRef: string;
  source: string;
  fullName: string;
  phone: string;
  email: string;
  serviceInterest: string;
  message: string | null;
  status: LeadStatus;
  receivedAt: string;
  lastActivityAt: string | null;
}

export type ActivityType = 'Call' | 'Email' | 'Message' | 'Meeting' | 'Note';

/** Mirrors the API's ActivityLogEntry. */
export interface ActivityLogEntry {
  id: string;
  type: ActivityType;
  note: string;
  occurredAt: string;
}

/** Mirrors the API's ActivityLogResponse. */
export interface ActivityLogResponse {
  items: ActivityLogEntry[];
}

/** Call these from an injection context (e.g. a component field). */
@Injectable({ providedIn: 'root' })
export class LeadsApi {
  /** All leads, newest first. */
  inbox() {
    return httpResource<InboxResponse>(() => '/api/leads');
  }

  /** One lead's details; refetches when `id` changes. */
  details(id: () => string) {
    return httpResource<LeadDetails>(() => `/api/leads/${encodeURIComponent(id())}`);
  }

  /** One lead's activity log, newest first; refetches when `id` changes. */
  activities(id: () => string) {
    return httpResource<ActivityLogResponse>(
      () => `/api/leads/${encodeURIComponent(id())}/activities`,
    );
  }
}
