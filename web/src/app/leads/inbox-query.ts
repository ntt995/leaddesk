import { ParamMap, Params } from '@angular/router';
import { InboxQuery, LEAD_STATUSES, LeadStatus } from './leads-api';

/** Mirrors the API's limits on `q` and `page`; anything outside them falls back to the default. */
export const SEARCH_MAX_LENGTH = 100;
const MAX_PAGE = 10000;

/**
 * Reads the inbox query from the URL. An unknown status means all statuses, a page that isn't a positive
 * integer means page 1, and the search is trimmed and cut to the API's limit, so an invalid value is never sent.
 */
export function parseInboxQuery(params: ParamMap): InboxQuery {
  const status = params.get('status');
  const page = params.get('page') ?? '';
  return {
    status: LEAD_STATUSES.includes(status as LeadStatus) ? (status as LeadStatus) : null,
    q: (params.get('q') ?? '').trim().slice(0, SEARCH_MAX_LENGTH),
    page: /^[1-9][0-9]*$/.test(page) && Number(page) <= MAX_PAGE ? Number(page) : 1,
  };
}

/** The URL query for `query`, leaving out each default so the plain inbox stays at `/leads`. */
export function toQueryParams(query: InboxQuery): Params {
  const params: Params = {};
  if (query.status) params['status'] = query.status;
  const q = query.q.trim();
  if (q) params['q'] = q;
  if (query.page > 1) params['page'] = query.page;
  return params;
}

export function sameInboxQuery(a: InboxQuery, b: InboxQuery): boolean {
  return a.status === b.status && a.q === b.q && a.page === b.page;
}

/** The pager's view of a page: its 1-based row range and whether there is a page either side. */
export function pageRange(page: number, pageSize: number, itemCount: number, totalCount: number) {
  const from = (page - 1) * pageSize + 1;
  return {
    from,
    to: from + itemCount - 1,
    hasPrevious: page > 1,
    hasNext: page * pageSize < totalCount,
    multiplePages: totalCount > pageSize,
  };
}
