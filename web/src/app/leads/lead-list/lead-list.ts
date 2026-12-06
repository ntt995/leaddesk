import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { LeadsApi } from '../leads-api';
import { STATUS_BADGE } from '../status-badge';
import { displayDate } from '../../shared/format-date';
import { isForbidden } from '../../shared/http-errors';

/** Compact inbox list for the list pane beside a lead's details. */
@Component({
  selector: 'app-lead-list',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './lead-list.html',
  host: { class: 'flex min-h-0 flex-1 flex-col' },
})
export class LeadList {
  protected readonly inbox = inject(LeadsApi).inbox();
  protected readonly statusBadge = STATUS_BADGE;
  protected readonly denied = computed(() => isForbidden(this.inbox.error()));

  protected readonly rows = computed(() => {
    if (!this.inbox.hasValue()) return [];
    const now = new Date();
    return this.inbox.value().items.map((lead) => ({
      ...lead,
      receivedAt: displayDate(lead.receivedAt, now),
    }));
  });

  protected retry(): void {
    this.inbox.reload();
  }
}
