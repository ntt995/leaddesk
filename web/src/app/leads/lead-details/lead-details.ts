import { Component, computed, inject, input } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { LeadsApi } from '../leads-api';
import { LeadList } from '../lead-list/lead-list';
import { STATUS_BADGE } from '../status-badge';
import { displayDate } from '../../shared/format-date';

/** `/leads/:id`: the compact inbox beside one lead's details and activity log. */
@Component({
  selector: 'app-lead-details',
  imports: [RouterLink, LeadList],
  templateUrl: './lead-details.html',
})
export class LeadDetails {
  /** Bound from the `:id` route param. */
  readonly id = input.required<string>();

  private readonly api = inject(LeadsApi);
  protected readonly lead = this.api.details(this.id);
  protected readonly activities = this.api.activities(this.id);
  protected readonly statusBadge = STATUS_BADGE;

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
}
