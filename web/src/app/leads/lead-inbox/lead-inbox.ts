import { Component, computed, inject } from '@angular/core';
import { InboxLead, LeadStatus, LeadsApi } from '../leads-api';
import { exactDateTime, relativeTime } from '../../shared/format-date';

interface DisplayDate {
  iso: string;
  relative: string;
  exact: string;
}

interface InboxRow extends Omit<InboxLead, 'receivedAt' | 'lastActivityAt'> {
  receivedAt: DisplayDate;
  lastActivityAt: DisplayDate | null;
}

const STATUS_BADGE: Record<LeadStatus, string> = {
  New: 'bg-status-new-bg text-status-new-text',
  Contacted: 'bg-status-contacted-bg text-status-contacted-text',
  Qualified: 'bg-status-qualified-bg text-status-qualified-text',
  Booked: 'bg-status-booked-bg text-status-booked-text',
  Lost: 'bg-status-lost-bg text-status-lost-text',
};

function displayDate(iso: string, now: Date): DisplayDate {
  const date = new Date(iso);
  return { iso, relative: relativeTime(date, now), exact: exactDateTime(date) };
}

@Component({
  selector: 'app-lead-inbox',
  templateUrl: './lead-inbox.html',
})
export class LeadInbox {
  protected readonly inbox = inject(LeadsApi).inbox();
  protected readonly statusBadge = STATUS_BADGE;

  protected readonly rows = computed<InboxRow[]>(() => {
    if (!this.inbox.hasValue()) return [];
    const now = new Date();
    return this.inbox.value().items.map((lead) => ({
      ...lead,
      receivedAt: displayDate(lead.receivedAt, now),
      lastActivityAt: lead.lastActivityAt ? displayDate(lead.lastActivityAt, now) : null,
    }));
  });

  protected retry(): void {
    this.inbox.reload();
  }
}
