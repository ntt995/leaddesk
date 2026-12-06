import { Component, computed, inject, input, linkedSignal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { ActivityForm } from '../activity-form/activity-form';
import { ActivityLogEntry, LeadsApi } from '../leads-api';
import { LeadList } from '../lead-list/lead-list';
import { STATUS_BADGE } from '../status-badge';
import { displayDate } from '../../shared/format-date';
import { isForbidden } from '../../shared/http-errors';
import { CurrentUserStore } from '../../auth/current-user';

/** `/leads/:id`: the compact inbox beside one lead's details and activity log. */
@Component({
  selector: 'app-lead-details',
  imports: [RouterLink, LeadList, ActivityForm],
  templateUrl: './lead-details.html',
})
export class LeadDetails {
  /** Bound from the `:id` route param. */
  readonly id = input.required<string>();

  private readonly api = inject(LeadsApi);
  protected readonly lead = this.api.details(this.id);
  protected readonly activities = this.api.activities(this.id);
  protected readonly statusBadge = STATUS_BADGE;
  /** The entry this lead's form saved last; marked "Saved" until the next save or another lead. */
  protected readonly lastSavedId = linkedSignal<string, string | null>({
    source: this.id,
    computation: () => null,
  });

  private readonly currentUser = inject(CurrentUserStore);
  /** The form is UX only; the API still answers 403 to anyone without the permission. */
  protected readonly canLog = computed(() => this.currentUser.can('activities:log'));
  protected readonly denied = computed(() => isForbidden(this.lead.error()));

  protected readonly notFound = computed(() => {
    const error = this.lead.error();
    return error instanceof HttpErrorResponse && error.status === 404;
  });

  protected readonly details = computed(() => {
    if (!this.lead.hasValue()) return null;
    const lead = this.lead.value();
    const now = new Date();
    return {
      ...lead,
      receivedAt: displayDate(lead.receivedAt, now),
      lastActivityAt: lead.lastActivityAt ? displayDate(lead.lastActivityAt, now) : null,
    };
  });

  protected readonly entries = computed(() => {
    if (!this.activities.hasValue()) return [];
    const now = new Date();
    return this.activities.value().items.map((entry) => ({
      ...entry,
      occurredAt: displayDate(entry.occurredAt, now),
    }));
  });

  protected retryDetails(): void {
    this.lead.reload();
  }

  protected retryActivities(): void {
    this.activities.reload();
  }

  /** Shows a confirmed entry without refetching: the log keeps API order, last activity only moves forward. */
  protected onActivitySaved(entry: ActivityLogEntry): void {
    this.lastSavedId.set(entry.id);

    if (this.activities.hasValue()) {
      this.activities.set({ items: withEntry(this.activities.value().items, entry) });
    } else {
      this.activities.reload();
    }

    if (this.lead.hasValue()) {
      const lead = this.lead.value();
      this.lead.set({ ...lead, lastActivityAt: later(lead.lastActivityAt, entry.occurredAt) });
    }
  }
}

/** Newest `occurredAt` first, then `id` descending: the API's order (UUIDv7 strings sort like the database). */
function withEntry(items: ActivityLogEntry[], entry: ActivityLogEntry): ActivityLogEntry[] {
  return [...items, entry].sort(
    (a, b) =>
      Date.parse(b.occurredAt) - Date.parse(a.occurredAt) ||
      (b.id < a.id ? -1 : b.id > a.id ? 1 : 0),
  );
}

function later(current: string | null, candidate: string): string {
  return current && Date.parse(current) >= Date.parse(candidate) ? current : candidate;
}
