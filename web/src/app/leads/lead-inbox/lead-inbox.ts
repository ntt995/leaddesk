import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { InboxLead, LeadsApi } from '../leads-api';
import { STATUS_BADGE } from '../status-badge';
import { DisplayDate, displayDate } from '../../shared/format-date';
import { isForbidden } from '../../shared/http-errors';

interface InboxRow extends Omit<InboxLead, 'receivedAt' | 'lastActivityAt'> {
  receivedAt: DisplayDate;
  lastActivityAt: DisplayDate | null;
}

@Component({
  selector: 'app-lead-inbox',
  imports: [RouterLink],
  templateUrl: './lead-inbox.html',
})
export class LeadInbox {
  protected readonly inbox = inject(LeadsApi).inbox();
  protected readonly statusBadge = STATUS_BADGE;
  /** The API refused: no Retry, it would be refused again. */
  protected readonly denied = computed(() => isForbidden(this.inbox.error()));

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
