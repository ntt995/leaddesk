import {
  Component,
  DestroyRef,
  ElementRef,
  computed,
  inject,
  linkedSignal,
  viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  InboxLead,
  InboxQuery,
  InboxResponse,
  LEAD_STATUSES,
  LeadStatus,
  LeadsApi,
} from '../leads-api';
import {
  SEARCH_MAX_LENGTH,
  pageRange,
  parseInboxQuery,
  sameInboxQuery,
  toQueryParams,
} from '../inbox-query';
import { STATUS_BADGE } from '../status-badge';
import { DisplayDate, displayDate } from '../../shared/format-date';
import { isForbidden } from '../../shared/http-errors';

interface InboxRow extends Omit<InboxLead, 'receivedAt' | 'lastActivityAt'> {
  receivedAt: DisplayDate;
  lastActivityAt: DisplayDate | null;
}

const SEARCH_DEBOUNCE_MS = 300;

/** `/leads`: the shared inbox. Status, search and page live in the URL; the server filters and pages. */
@Component({
  selector: 'app-lead-inbox',
  imports: [RouterLink],
  templateUrl: './lead-inbox.html',
})
export class LeadInbox {
  private readonly router = inject(Router);
  private readonly queryParams = toSignal(inject(ActivatedRoute).queryParamMap, {
    requireSync: true,
  });
  protected readonly query = computed(() => parseInboxQuery(this.queryParams()), {
    equal: sameInboxQuery,
  });

  protected readonly inbox = inject(LeadsApi).inbox(this.query);
  /** The last loaded page: it stays on screen while the next query loads. */
  protected readonly response = linkedSignal<InboxResponse | undefined, InboxResponse | undefined>({
    source: () => (this.inbox.hasValue() ? this.inbox.value() : undefined),
    computation: (value, previous) => value ?? previous?.value,
  });
  protected readonly refreshing = computed(
    () => this.inbox.isLoading() && this.response() !== undefined,
  );

  protected readonly statuses = LEAD_STATUSES;
  protected readonly statusBadge = STATUS_BADGE;
  protected readonly searchMaxLength = SEARCH_MAX_LENGTH;
  /** The API refused: no Retry, it would be refused again. */
  protected readonly denied = computed(() => isForbidden(this.inbox.error()));
  protected readonly filtered = computed(() => this.query().status !== null || this.query().q !== '');

  /**
   * What the search box shows. It follows the URL (first load, Back, Clear filters) but keeps what the
   * user typed when that only differs by surrounding spaces, so a settled search doesn't eat a trailing space.
   */
  protected readonly searchText = linkedSignal<string, string>({
    source: () => this.query().q,
    computation: (q, previous) => (previous && previous.value.trim() === q ? previous.value : q),
  });
  private readonly searchInput = viewChild.required<ElementRef<HTMLInputElement>>('searchInput');
  private searchTimer: ReturnType<typeof setTimeout> | undefined;

  protected readonly rows = computed<InboxRow[]>(() => {
    const response = this.response();
    if (!response) return [];
    const now = new Date();
    return response.items.map((lead) => ({
      ...lead,
      receivedAt: displayDate(lead.receivedAt, now),
      lastActivityAt: lead.lastActivityAt ? displayDate(lead.lastActivityAt, now) : null,
    }));
  });

  protected readonly pager = computed(() => {
    const response = this.response();
    if (!response) return null;
    return pageRange(response.page, response.pageSize, response.items.length, response.totalCount);
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.searchTimer));
  }

  protected onStatusChange(value: string): void {
    const status = LEAD_STATUSES.includes(value as LeadStatus) ? (value as LeadStatus) : null;
    this.show({ ...this.query(), status, page: 1 });
  }

  protected onSearchInput(value: string): void {
    this.searchText.set(value);
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => {
      const q = value.trim();
      // Only surrounding spaces changed: the results would be the same, so stay on this page.
      if (q === this.query().q) return;
      this.show({ ...this.query(), q, page: 1 }, { replaceUrl: true });
    }, SEARCH_DEBOUNCE_MS);
  }

  protected goToPage(page: number): void {
    this.show({ ...this.query(), page });
  }

  protected clearFilters(): void {
    clearTimeout(this.searchTimer);
    this.searchText.set('');
    this.show({ status: null, q: '', page: 1 });
    this.searchInput().nativeElement.focus();
  }

  protected retry(): void {
    this.inbox.reload();
  }

  /** Status and paging add a history entry, so Back returns to the previous view; search replaces it. */
  private show(query: InboxQuery, options: { replaceUrl?: boolean } = {}): void {
    void this.router.navigate(['/leads'], { queryParams: toQueryParams(query), ...options });
  }
}
