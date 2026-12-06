import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { InboxLead } from '../leads-api';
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

describe('LeadList', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [LeadList],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function renderWith(response: () => void) {
    const fixture = TestBed.createComponent(LeadList);
    fixture.detectChanges();
    TestBed.tick();
    response();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('links each lead to its details page in API order', async () => {
    const first = lead({ fullName: 'Amelia Hart' });
    const second = lead({ fullName: 'Priya Raman', status: 'Contacted' });
    const element = await renderWith(() =>
      http.expectOne('/api/leads').flush({ items: [first, second] }),
    );

    const links = Array.from(element.querySelectorAll<HTMLAnchorElement>('li a'));
    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      `/leads/${first.id}`,
      `/leads/${second.id}`,
    ]);
    expect(links[0].textContent).toContain('Amelia Hart');
    expect(links[1].textContent).toContain('Contacted');
  });

  it('shows the empty state when there are no leads', async () => {
    const element = await renderWith(() => http.expectOne('/api/leads').flush({ items: [] }));

    expect(element.querySelector('[data-state="empty"]')?.textContent).toContain('No leads yet');
  });

  it('shows the no-access state, without Retry, when reading leads is forbidden', async () => {
    const element = await renderWith(() =>
      http.expectOne('/api/leads').flush(null, { status: 403, statusText: 'Forbidden' }),
    );

    const denied = element.querySelector('[data-state="denied"]');
    expect(denied?.getAttribute('role')).toBe('alert');
    expect(denied?.textContent).toContain("You don't have access to leads");
    expect(denied?.querySelector('button')).toBeNull();
    expect(element.querySelector('[data-state="error"]')).toBeNull();
  });

  it('shows the error state and retries on request', async () => {
    const element = await renderWith(() =>
      http.expectOne('/api/leads').flush('boom', { status: 500, statusText: 'Server Error' }),
    );

    const error = element.querySelector('[data-state="error"]');
    expect(error?.getAttribute('role')).toBe('alert');
    error?.querySelector('button')?.click();
    TestBed.tick();
    http.expectOne('/api/leads').flush({ items: [] });
  });
});
