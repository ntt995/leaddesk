import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { InboxLead, InboxResponse } from '../leads-api';
import { LeadList } from './lead-list';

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

@Component({ template: '' })
class Blank {}

describe('LeadList', () => {
  let http: HttpTestingController;
  let router: Router;
  let fixture: ComponentFixture<LeadList>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [LeadList],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'leads/:id', component: Blank }]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => http.verify());

  const inboxRequest = () => http.expectOne((req) => req.url === '/api/leads');

  async function renderWith(respond: () => void, url = '/leads/open-lead') {
    await router.navigateByUrl(url);
    fixture = TestBed.createComponent(LeadList);
    fixture.detectChanges();
    TestBed.tick();
    respond();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  const button = (element: HTMLElement, text: string) =>
    Array.from(element.querySelectorAll('button')).find((b) => b.textContent?.trim() === text);

  it('requests the page in the URL query', async () => {
    await renderWith(() => {
      const req = inboxRequest();
      expect(req.request.params.get('status')).toBe('Booked');
      expect(req.request.params.get('q')).toBe('maria');
      expect(req.request.params.get('page')).toBe('2');
      expect(req.request.params.get('pageSize')).toBe('10');
      req.flush(page([], { page: 2, totalCount: 12 }));
    }, '/leads/open-lead?status=Booked&q=maria&page=2');
  });

  it('links each lead to its details page in API order, keeping the query', async () => {
    const first = lead({ fullName: 'Amelia Hart' });
    const second = lead({ fullName: 'Priya Raman', status: 'Contacted' });
    const element = await renderWith(
      () => inboxRequest().flush(page([first, second])),
      '/leads/open-lead?status=New',
    );

    const links = Array.from(element.querySelectorAll<HTMLAnchorElement>('li a'));
    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      `/leads/${first.id}?status=New`,
      `/leads/${second.id}?status=New`,
    ]);
    expect(links[0].textContent).toContain('Amelia Hart');
    expect(links[1].textContent).toContain('Contacted');
  });

  it('marks the open lead as the current page', async () => {
    const open = lead({ id: 'open-lead', fullName: 'Amelia Hart' });
    const element = await renderWith(
      () => inboxRequest().flush(page([open, lead({})])),
      '/leads/open-lead?page=1',
    );

    const links = Array.from(element.querySelectorAll<HTMLAnchorElement>('li a'));
    expect(links.map((link) => link.getAttribute('aria-current'))).toEqual(['page', null]);
  });

  it('marks only the leads nobody has followed up yet', async () => {
    const element = await renderWith(() =>
      inboxRequest().flush(
        page([lead({}), lead({ lastActivityAt: new Date().toISOString() })]),
      ),
    );

    const items = Array.from(element.querySelectorAll('li'));
    expect(items[0].querySelector('[data-marker="no-follow-up"]')?.textContent?.trim()).toBe(
      'No follow-up yet',
    );
    expect(items[1].querySelector('[data-marker]')).toBeNull();
  });

  it('shows the total count and a compact pager that changes only the page', async () => {
    const element = await renderWith(
      () => inboxRequest().flush(page(leads(10), { totalCount: 12 })),
      '/leads/open-lead?status=New',
    );

    expect(element.querySelector('[data-count]')?.textContent?.trim()).toBe('12 leads');
    expect(element.querySelector('[data-range]')?.textContent?.trim()).toBe('1–10 of 12');
    expect(button(element, 'Previous')?.getAttribute('aria-disabled')).toBe('true');

    button(element, 'Previous')?.click();
    await new Promise((resolve) => setTimeout(resolve));
    expect(router.url).toBe('/leads/open-lead?status=New');

    button(element, 'Next')?.click();
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
    expect(router.url).toBe('/leads/open-lead?status=New&page=2');
    const next = inboxRequest();
    expect(next.request.params.get('page')).toBe('2');
    next.flush(page(leads(2), { page: 2, totalCount: 12 }));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(element.querySelector('[data-range]')?.textContent?.trim()).toBe('11–12 of 12');
    expect(button(element, 'Next')?.getAttribute('aria-disabled')).toBe('true');
  });

  it('requests the same page again on reload()', async () => {
    await renderWith(
      () => inboxRequest().flush(page(leads(10), { totalCount: 12 })),
      '/leads/open-lead?page=2',
    );

    fixture.componentInstance.reload();
    TestBed.tick();

    const again = inboxRequest();
    expect(again.request.params.get('page')).toBe('2');
    again.flush(page(leads(2), { page: 2, totalCount: 12 }));
  });

  it('shows the empty state when there are no leads', async () => {
    const element = await renderWith(() => inboxRequest().flush(page([])));

    expect(element.querySelector('[data-state="empty"]')?.textContent).toContain('No leads yet');
  });

  it('says when the filters match nothing', async () => {
    const element = await renderWith(
      () => inboxRequest().flush(page([])),
      '/leads/open-lead?q=zzz',
    );

    expect(element.querySelector('[data-state="empty"]')?.textContent).toContain(
      'No leads match these filters',
    );
  });

  it('shows the no-access state, without Retry, when reading leads is forbidden', async () => {
    const element = await renderWith(() =>
      inboxRequest().flush(null, { status: 403, statusText: 'Forbidden' }),
    );

    const denied = element.querySelector('[data-state="denied"]');
    expect(denied?.getAttribute('role')).toBe('alert');
    expect(denied?.textContent).toContain("You don't have access to leads");
    expect(denied?.querySelector('button')).toBeNull();
    expect(element.querySelector('[data-state="error"]')).toBeNull();
  });

  it('shows the error state and retries on request', async () => {
    const element = await renderWith(() =>
      inboxRequest().flush('boom', { status: 500, statusText: 'Server Error' }),
    );

    const error = element.querySelector('[data-state="error"]');
    expect(error?.getAttribute('role')).toBe('alert');
    error?.querySelector('button')?.click();
    TestBed.tick();
    inboxRequest().flush(page([]));
  });
});
