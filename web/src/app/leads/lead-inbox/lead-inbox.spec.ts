import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { InboxLead } from '../leads-api';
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

describe('LeadInbox', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [LeadInbox],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function render() {
    const fixture = TestBed.createComponent(LeadInbox);
    // Not whenStable(): the pending request keeps the app unstable until flushed.
    fixture.detectChanges();
    TestBed.tick();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  async function settle(fixture: Awaited<ReturnType<typeof render>>['fixture']) {
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('shows a loading state until the inbox arrives', async () => {
    const { element } = await render();

    expect(element.querySelector('[data-state="loading"]')?.textContent).toContain('Loading leads');
    http.expectOne('/api/leads').flush({ items: [] });
  });

  it('renders rows in the order the API returns them', async () => {
    const { fixture, element } = await render();
    http.expectOne('/api/leads').flush({
      items: [
        lead({ fullName: 'Amelia Hart', status: 'New' }),
        lead({
          fullName: 'Priya Raman',
          status: 'Contacted',
          lastActivityAt: new Date().toISOString(),
        }),
      ],
    });
    await settle(fixture);

    const rows = Array.from(element.querySelectorAll('tbody tr'));
    expect(rows.map((row) => row.querySelector('td')?.textContent?.trim())).toEqual([
      'Amelia Hart',
      'Priya Raman',
    ]);
    expect(rows[0].textContent).toContain('No activity yet');
    expect(rows[1].textContent).toContain('Contacted');
    expect(rows[0].querySelector('time')?.getAttribute('datetime')).toBeTruthy();
  });

  it('shows the empty state when there are no leads', async () => {
    const { fixture, element } = await render();
    http.expectOne('/api/leads').flush({ items: [] });
    await settle(fixture);

    expect(element.querySelector('[data-state="empty"]')?.textContent).toContain('No leads yet');
    expect(element.querySelector('table')).toBeNull();
  });

  it('shows the error state and retries on request', async () => {
    const { fixture, element } = await render();
    http.expectOne('/api/leads').flush('boom', { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    const error = element.querySelector('[data-state="error"]');
    expect(error?.getAttribute('role')).toBe('alert');
    expect(error?.textContent).toContain("The inbox couldn't load");

    error?.querySelector('button')?.click();
    TestBed.tick();
    http.expectOne('/api/leads').flush({ items: [lead({ fullName: 'Amelia Hart' })] });
    await settle(fixture);

    expect(element.querySelector('[data-state="error"]')).toBeNull();
    expect(element.querySelector('tbody td')?.textContent?.trim()).toBe('Amelia Hart');
  });
});
