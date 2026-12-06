import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpRequest, provideHttpClient } from '@angular/common/http';
import { Router, provideRouter } from '@angular/router';
import {
  HttpTestingController,
  TestRequest,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { InboxLead, InboxResponse } from '../leads-api';
import { LeadInbox } from './lead-inbox';

const lead = (overrides: Partial<InboxLead>): InboxLead => ({
  id: crypto.randomUUID(),
  fullName: 'Jane Doe',
  phone: '+1 555 0100',
  email: 'jane.doe@example.com',
  serviceInterest: 'Teeth whitening',
  status: 'New',
  receivedAt: new Date().toISOString(),
  lastActivityAt: null,
  ...overrides,
});

const page = (items: InboxLead[], overrides: Partial<InboxResponse> = {}): InboxResponse => ({
  items,
  page: 1,
  pageSize: 10,
  totalCount: items.length,
  withoutFollowUpCount: items.filter((item) => item.lastActivityAt === null).length,
  ...overrides,
});

const leads = (count: number) =>
  Array.from({ length: count }, (_, i) => lead({ fullName: `Lead ${i + 1}` }));

/** The routed component is never rendered here; the route only makes `/leads` navigable. */
@Component({ template: '' })
class Blank {}

describe('LeadInbox', () => {
  let http: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [LeadInbox],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'leads', component: Blank },
          { path: 'leads/:id', component: Blank },
        ]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    vi.useRealTimers();
    http.verify();
  });

  async function render(url = '/leads') {
    await router.navigateByUrl(url);
    const fixture = TestBed.createComponent(LeadInbox);
    // Not whenStable(): the pending request keeps the app unstable until flushed.
    fixture.detectChanges();
    TestBed.tick();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  async function settle(fixture: ComponentFixture<LeadInbox>) {
    await fixture.whenStable();
    fixture.detectChanges();
  }

  /**
   * Lets a navigation land and the inbox send its next request. Not whenStable(): that request stays
   * pending, which keeps the app unstable.
   */
  async function afterNavigation(fixture: ComponentFixture<LeadInbox>) {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
    fixture.detectChanges();
  }

  const isInbox = (req: HttpRequest<unknown>) => req.url === '/api/leads';
  const inboxRequest = (): TestRequest => http.expectOne(isInbox);
  const params = (req: TestRequest) =>
    Object.fromEntries(req.request.params.keys().map((key) => [key, req.request.params.get(key)]));
  const queryOf = (url: string) => router.parseUrl(url).queryParams;

  const statusSelect = (element: HTMLElement) =>
    element.querySelector<HTMLSelectElement>('#inbox-status')!;
  const searchInput = (element: HTMLElement) =>
    element.querySelector<HTMLInputElement>('#inbox-search')!;
  const button = (element: HTMLElement, text: string) =>
    Array.from(element.querySelectorAll('button')).find((b) => b.textContent?.trim() === text);
  const count = (element: HTMLElement) =>
    element.querySelector('[data-count]')?.textContent?.replace(/\s+/g, ' ').trim();

  it('shows a loading state until the inbox arrives', async () => {
    const { element } = await render();

    expect(element.querySelector('[data-state="loading"]')?.textContent).toContain('Loading leads');
    inboxRequest().flush(page([]));
  });

  it('requests the first page of every lead by default', async () => {
    await render();

    const req = inboxRequest();
    expect(params(req)).toEqual({ page: '1', pageSize: '10' });
    req.flush(page([]));
  });

  it('sends the URL query with the request', async () => {
    await render('/leads?status=Booked&q=%20maria%20&page=2');

    const req = inboxRequest();
    expect(params(req)).toEqual({ status: 'Booked', q: 'maria', page: '2', pageSize: '10' });
    req.flush(page([]));
  });

  it('sends defaults for invalid URL values', async () => {
    await render('/leads?status=Pending&page=abc&q=%20%20');

    const req = inboxRequest();
    expect(params(req)).toEqual({ page: '1', pageSize: '10' });
    req.flush(page([]));
  });

  it('shows the URL query in the toolbar', async () => {
    const { fixture, element } = await render('/leads?status=Lost&q=maria');
    inboxRequest().flush(page([]));
    await settle(fixture);

    expect(statusSelect(element).value).toBe('Lost');
    expect(searchInput(element).value).toBe('maria');
    expect(element.querySelector('label[for="inbox-status"]')?.textContent).toContain('Status');
    expect(element.querySelector('label[for="inbox-search"]')?.textContent).toContain('Search');
  });

  it('renders rows in the order the API returns them', async () => {
    const { fixture, element } = await render();
    inboxRequest().flush(
      page([
        lead({ fullName: 'Amelia Hart', status: 'New' }),
        lead({
          fullName: 'Priya Raman',
          status: 'Contacted',
          lastActivityAt: new Date().toISOString(),
        }),
      ]),
    );
    await settle(fixture);

    const rows = Array.from(element.querySelectorAll('tbody tr'));
    expect(rows.map((row) => row.querySelector('td a')?.textContent?.trim())).toEqual([
      'Amelia Hart',
      'Priya Raman',
    ]);
    expect(rows[0].textContent).toContain('No activity yet');
    expect(rows[1].textContent).toContain('Contacted');
    expect(rows[0].querySelector('time')?.getAttribute('datetime')).toBeTruthy();
  });

  it('marks only the leads nobody has followed up yet', async () => {
    const { fixture, element } = await render();
    inboxRequest().flush(
      page([
        lead({ fullName: 'Amelia Hart' }),
        lead({ fullName: 'Priya Raman', lastActivityAt: new Date().toISOString() }),
      ]),
    );
    await settle(fixture);

    const rows = Array.from(element.querySelectorAll('tbody tr'));
    const marker = rows[0].querySelector('[data-marker="no-follow-up"]');
    expect(marker?.textContent?.trim()).toBe('No follow-up yet');
    expect(marker?.querySelector('[aria-hidden="true"]')).not.toBeNull();
    expect(rows[1].querySelector('[data-marker]')).toBeNull();
  });

  it.each([
    [page(leads(48), { totalCount: 48, withoutFollowUpCount: 3 }), '48 leads · 3 without follow-up'],
    [page([lead({})], { withoutFollowUpCount: 1 }), '1 lead · 1 without follow-up'],
    [page([lead({ lastActivityAt: new Date().toISOString() })]), '1 lead'],
  ])('shows the header count in a status region', async (response, text) => {
    const { fixture, element } = await render();
    inboxRequest().flush(response);
    await settle(fixture);

    expect(count(element)).toBe(text);
    expect(element.querySelector('[data-count]')?.getAttribute('role')).toBe('status');
  });

  it('links each lead name to its details page, keeping the query', async () => {
    const { fixture, element } = await render('/leads?status=New&page=2');
    const first = lead({ fullName: 'Amelia Hart' });
    const second = lead({ fullName: 'Priya Raman' });
    inboxRequest().flush(page([first, second], { page: 2, totalCount: 12 }));
    await settle(fixture);

    const links = Array.from(element.querySelectorAll<HTMLAnchorElement>('tbody td:first-child a'));
    expect(links.map((link) => [link.textContent?.trim(), link.getAttribute('href')])).toEqual([
      ['Amelia Hart', `/leads/${first.id}?status=New&page=2`],
      ['Priya Raman', `/leads/${second.id}?status=New&page=2`],
    ]);
  });

  describe('pager', () => {
    it('shows the range, with Previous disabled on the first page', async () => {
      const { fixture, element } = await render();
      inboxRequest().flush(page(leads(10), { totalCount: 48 }));
      await settle(fixture);

      const nav = element.querySelector('nav[aria-label="Inbox pages"]');
      expect(nav?.querySelector('[data-range]')?.textContent?.trim()).toBe('Showing 1–10 of 48');
      expect(button(element, 'Previous')?.getAttribute('aria-disabled')).toBe('true');
      expect(button(element, 'Previous')?.hasAttribute('disabled')).toBe(false);
      expect(button(element, 'Next')?.hasAttribute('aria-disabled')).toBe(false);
    });

    it('disables Next on the last page and ignores its click', async () => {
      const { fixture, element } = await render('/leads?page=5');
      inboxRequest().flush(page(leads(8), { page: 5, totalCount: 48 }));
      await settle(fixture);

      expect(element.querySelector('[data-range]')?.textContent?.trim()).toBe('Showing 41–48 of 48');
      expect(button(element, 'Next')?.getAttribute('aria-disabled')).toBe('true');

      button(element, 'Next')?.click();
      await afterNavigation(fixture);
      expect(router.url).toBe('/leads?page=5');
    });

    it('has no buttons when everything fits on one page', async () => {
      const { fixture, element } = await render();
      inboxRequest().flush(page(leads(4)));
      await settle(fixture);

      expect(element.querySelector('[data-range]')?.textContent?.trim()).toBe('Showing 1–4 of 4');
      expect(button(element, 'Previous')).toBeUndefined();
      expect(button(element, 'Next')).toBeUndefined();
    });

    it('goes to the next page, keeping the filters', async () => {
      const { fixture, element } = await render('/leads?status=New');
      inboxRequest().flush(page(leads(10), { totalCount: 12 }));
      await settle(fixture);

      button(element, 'Next')?.click();
      await afterNavigation(fixture);

      expect(queryOf(router.url)).toEqual({ status: 'New', page: '2' });
      const next = inboxRequest();
      expect(params(next)).toEqual({ status: 'New', page: '2', pageSize: '10' });
      next.flush(page(leads(2), { page: 2, totalCount: 12 }));
    });
  });

  it('keeps the previous rows, marked busy, while the next page loads', async () => {
    const { fixture, element } = await render();
    inboxRequest().flush(page(leads(10), { totalCount: 12 }));
    await settle(fixture);

    button(element, 'Next')?.click();
    await afterNavigation(fixture);
    fixture.detectChanges();

    const region = element.querySelector('[data-state="ready"]');
    expect(region?.getAttribute('aria-busy')).toBe('true');
    expect(element.querySelectorAll('tbody tr')).toHaveLength(10);
    expect(element.querySelector('[data-state="loading"]')).toBeNull();

    inboxRequest().flush(page(leads(2), { page: 2, totalCount: 12 }));
    await settle(fixture);
    expect(element.querySelector('[data-state="ready"]')?.getAttribute('aria-busy')).toBe('false');
    expect(element.querySelectorAll('tbody tr')).toHaveLength(2);
  });

  it('filters by status from page 1', async () => {
    const { fixture, element } = await render('/leads?q=maria&page=3');
    inboxRequest().flush(page([], { page: 3, totalCount: 0 }));
    await settle(fixture);

    const select = statusSelect(element);
    select.value = 'Booked';
    select.dispatchEvent(new Event('change'));
    await afterNavigation(fixture);

    expect(queryOf(router.url)).toEqual({ status: 'Booked', q: 'maria' });
    const req = inboxRequest();
    expect(params(req)).toEqual({ status: 'Booked', q: 'maria', page: '1', pageSize: '10' });
    req.flush(page([]));
  });

  it('searches 300 ms after typing stops, from page 1', async () => {
    const { fixture, element } = await render('/leads?status=New&page=2');
    inboxRequest().flush(page(leads(2), { page: 2, totalCount: 12 }));
    await settle(fixture);

    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    const input = searchInput(element);
    input.value = 'mar';
    input.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(200);
    input.value = 'maria ';
    input.dispatchEvent(new Event('input'));
    vi.advanceTimersByTime(299);
    expect(router.url).toBe('/leads?status=New&page=2');
    vi.advanceTimersByTime(1);
    vi.useRealTimers();
    await afterNavigation(fixture);

    expect(queryOf(router.url)).toEqual({ status: 'New', q: 'maria' });
    const req = inboxRequest();
    expect(params(req)).toEqual({ status: 'New', q: 'maria', page: '1', pageSize: '10' });
    req.flush(page([]));
    await settle(fixture);
    // The settled search doesn't trim what the user is still typing.
    expect(searchInput(element).value).toBe('maria ');
  });

  it('shows no matches when a filter finds nothing, and clears the filters', async () => {
    const { fixture, element } = await render('/leads?status=Lost&q=zzz');
    inboxRequest().flush(page([]));
    await settle(fixture);

    const state = element.querySelector('[data-state="no-matches"]');
    expect(state?.textContent).toContain('No leads match these filters');
    expect(element.querySelector('[data-state="empty"]')).toBeNull();
    expect(count(element)).toBe('0 leads');

    button(element, 'Clear filters')?.click();
    await afterNavigation(fixture);

    expect(router.url).toBe('/leads');
    expect(searchInput(element).value).toBe('');
    expect(document.activeElement).toBe(searchInput(element));
    const req = inboxRequest();
    expect(params(req)).toEqual({ page: '1', pageSize: '10' });
    req.flush(page(leads(3)));
    await settle(fixture);
    expect(statusSelect(element).value).toBe('');
    expect(element.querySelectorAll('tbody tr')).toHaveLength(3);
  });

  it('shows the empty state when there are no leads at all', async () => {
    const { fixture, element } = await render();
    inboxRequest().flush(page([]));
    await settle(fixture);

    expect(element.querySelector('[data-state="empty"]')?.textContent).toContain('No leads yet');
    expect(element.querySelector('[data-state="no-matches"]')).toBeNull();
    expect(element.querySelector('table')).toBeNull();
  });

  it('shows a page past the end, and goes back to the first page', async () => {
    const { fixture, element } = await render('/leads?status=New&page=9');
    inboxRequest().flush(page([], { page: 9, totalCount: 12 }));
    await settle(fixture);

    expect(element.querySelector('[data-state="past-last-page"]')?.textContent).toContain(
      'There are no leads on page 9',
    );

    button(element, 'Go to first page')?.click();
    await afterNavigation(fixture);

    expect(router.url).toBe('/leads?status=New');
    inboxRequest().flush(page(leads(10), { totalCount: 12 }));
  });

  it('shows the no-access state, without Retry or toolbar, when reading leads is forbidden', async () => {
    const { fixture, element } = await render();
    inboxRequest().flush(null, { status: 403, statusText: 'Forbidden' });
    await settle(fixture);

    const denied = element.querySelector('[data-state="denied"]');
    expect(denied?.getAttribute('role')).toBe('alert');
    expect(denied?.textContent).toContain("You don't have access to leads");
    expect(denied?.querySelector('button')).toBeNull();
    expect(element.querySelector('[data-state="error"]')).toBeNull();
    expect(element.querySelector('#inbox-search')).toBeNull();
  });

  it('shows the error state and retries on request', async () => {
    const { fixture, element } = await render();
    inboxRequest().flush('boom', { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    const error = element.querySelector('[data-state="error"]');
    expect(error?.getAttribute('role')).toBe('alert');
    expect(error?.textContent).toContain("The inbox couldn't load");

    error?.querySelector('button')?.click();
    TestBed.tick();
    inboxRequest().flush(page([lead({ fullName: 'Amelia Hart' })]));
    await settle(fixture);

    expect(element.querySelector('[data-state="error"]')).toBeNull();
    expect(element.querySelector('tbody td a')?.textContent?.trim()).toBe('Amelia Hart');
  });
});
