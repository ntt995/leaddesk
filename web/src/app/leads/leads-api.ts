import { Injectable, inject } from '@angular/core';
import { HttpClient, httpResource } from '@angular/common/http';
import { Observable } from 'rxjs';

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

/** Activity types in API order. */
export const ACTIVITY_TYPES: readonly ActivityType[] = ['Call', 'Email', 'Message', 'Meeting', 'Note'];

/** Mirrors the API's Activity.NoteMaxLength. */
export const NOTE_MAX_LENGTH = 2000;

/** Mirrors the API's ActivityLogEntry. */
export interface ActivityLogEntry {
  id: string;
  type: ActivityType;
  note: string;
  occurredAt: string;
  /** Display name of the user who logged it. */
  authorName: string;
}

/** Mirrors the API's ActivityLogResponse. */
export interface ActivityLogResponse {
  items: ActivityLogEntry[];
}

/** Body of `POST /api/leads/{id}/activities`. */
export interface LogActivityRequest {
  type: ActivityType;
  note: string;
  /** ISO 8601 with an offset. */
  occurredAt: string;
}

/** The resource methods must be called from an injection context (e.g. a component field). */
@Injectable({ providedIn: 'root' })
export class LeadsApi {
  private readonly http = inject(HttpClient);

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

  /** Logs a follow-up; emits the stored entry once the server confirms it. */
  logActivity(leadId: string, request: LogActivityRequest): Observable<ActivityLogEntry> {
    return this.http.post<ActivityLogEntry>(
      `/api/leads/${encodeURIComponent(leadId)}/activities`,
      request,
    );
  }
}
