import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { LeadsApi } from '../leads-api';
import { pageRange, parseInboxQuery, sameInboxQuery } from '../inbox-query';
import { STATUS_BADGE } from '../status-badge';
import { displayDate } from '../../shared/format-date';
import { isForbidden } from '../../shared/http-errors';

/**
 * Compact inbox list for the list pane beside a lead's details. It shows the same page as the inbox,
 * from the same URL query; the filters themselves change on `/leads`.
 */
@Component({
  selector: 'app-lead-list',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './lead-list.html',
  host: { class: 'flex min-h-0 flex-1 flex-col' },
})
export class LeadList {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly queryParams = toSignal(this.route.queryParamMap, { requireSync: true });
  private readonly query = computed(() => parseInboxQuery(this.queryParams()), {
    equal: sameInboxQuery,
  });

  protected readonly inbox = inject(LeadsApi).inbox(this.query);
  protected readonly statusBadge = STATUS_BADGE;
  protected readonly denied = computed(() => isForbidden(this.inbox.error()));
  protected readonly filtered = computed(() => this.query().status !== null || this.query().q !== '');

  protected readonly rows = computed(() => {
    if (!this.inbox.hasValue()) return [];
    const now = new Date();
    return this.inbox.value().items.map((lead) => ({
      ...lead,
      receivedAt: displayDate(lead.receivedAt, now),
    }));
  });

  protected readonly pager = computed(() => {
    if (!this.inbox.hasValue()) return null;
    const { page, pageSize, items, totalCount } = this.inbox.value();
    return pageRange(page, pageSize, items.length, totalCount);
  });

  /** Fetches the page again, e.g. after the open lead changed. */
  reload(): void {
    this.inbox.reload();
  }

  protected retry(): void {
    this.inbox.reload();
  }

  /** Changes only `page` in the current URL, so the open lead stays open. */
  protected goToPage(page: number): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { page: page > 1 ? page : null },
      queryParamsHandling: 'merge',
    });
  }
}
