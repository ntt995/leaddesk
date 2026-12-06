import { Component, computed, inject, input, linkedSignal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { ActivityForm } from '../activity-form/activity-form';
import { StatusControl } from '../status-control/status-control';
import { ActivityLogEntry, LeadsApi } from '../leads-api';
import { LeadList } from '../lead-list/lead-list';
import { STATUS_BADGE } from '../status-badge';
import { displayDate } from '../../shared/format-date';
import { isForbidden } from '../../shared/http-errors';
import { CurrentUserStore } from '../../auth/current-user';

/** `/leads/:id`: the compact inbox beside one lead's details and activity log. */
@Component({
  selector: 'app-lead-details',
  imports: [RouterLink, LeadList, ActivityForm, StatusControl],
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

  /** Always in the DOM (only hidden on narrow screens), so reloading it is always safe. */
  private readonly list = viewChild.required(LeadList);

  private readonly currentUser = inject(CurrentUserStore);
  /** The form is UX only; the API still answers 403 to anyone without the permission. */
  protected readonly canLog = computed(() => this.currentUser.can('activities:log'));
  protected readonly canChangeStatus = computed(() => this.currentUser.can('leads:change-status'));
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

  /**
   * A saved activity can change the status too, so the lead, its log and the side list (badge and
   * follow-up marker) come back from the API.
   */
  protected onActivitySaved(entry: ActivityLogEntry): void {
    this.lastSavedId.set(entry.id);
    this.reloadLead();
  }

  protected onStatusChanged(): void {
    this.lastSavedId.set(null);
    this.reloadLead();
  }

  private reloadLead(): void {
    this.lead.reload();
    this.activities.reload();
    this.list().reload();
  }
}
