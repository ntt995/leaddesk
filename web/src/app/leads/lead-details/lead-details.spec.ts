import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { ActivityLogEntry, InboxResponse, LeadDetails as LeadDetailsDto } from '../leads-api';
import { Permission } from '../../auth/current-user';
import { LeadDetails } from './lead-details';

const LEAD_ID = '0193a6b2-0000-7000-8000-000000000001';

const leadDto = (overrides: Partial<LeadDetailsDto> = {}): LeadDetailsDto => ({
  id: LEAD_ID,
  externalRef: 'BK-20931',
  source: 'booking',
  fullName: 'Priya Raman',
  phone: '+1 555 0163',
  email: 'priya.raman@example.com',
  serviceInterest: 'Dental implant',
  message: 'Weekday mornings suit me best.',
  status: 'Contacted',
  receivedAt: new Date().toISOString(),
  lastActivityAt: null,
  version: 41,
  ...overrides,
});

const entry = (overrides: Partial<ActivityLogEntry>): ActivityLogEntry => ({
  id: crypto.randomUUID(),
  type: 'Call',
  note: 'Left a voicemail.',
  occurredAt: new Date().toISOString(),
  authorName: 'Maya Chen',
  fromStatus: null,
  toStatus: null,
  ...overrides,
});

const serverError = { status: 500, statusText: 'Server Error' };

const emptyInbox: InboxResponse = {
  items: [],
  page: 1,
  pageSize: 10,
  totalCount: 0,
  withoutFollowUpCount: 0,
};

describe('LeadDetails', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [LeadDetails],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const ALL: Permission[] = ['activities:log', 'leads:change-status', 'leads:read'];

  /** Renders the page; `permissions` answers /api/me, or null leaves it pending. */
  function render(id = LEAD_ID, permissions: Permission[] | null = ALL) {
    const fixture = TestBed.createComponent(LeadDetails);
    fixture.componentRef.setInput('id', id);
    // Not whenStable(): pending requests keep the app unstable until flushed.
    fixture.detectChanges();
    TestBed.tick();
    // The compact list pane loads the inbox; these tests are about the details pane.
    inboxRequest().flush(emptyInbox);
    if (permissions) flushMe(permissions);
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function flushMe(permissions: Permission[]) {
    http
      .expectOne('/api/me')
      .flush({ id: 'u1', displayName: 'Maya Chen', email: null, permissions });
  }

  async function settle(fixture: ComponentFixture<LeadDetails>) {
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const inboxRequest = () => http.expectOne((req) => req.url === '/api/leads');
  const detailsRequest = (id = LEAD_ID) => http.expectOne(`/api/leads/${id}`);
  const activitiesRequest = (id = LEAD_ID) => http.expectOne(`/api/leads/${id}/activities`);

  it('shows a loading state until the lead arrives', () => {
    const { element } = render();

    expect(element.querySelector('[data-state="loading"]')?.getAttribute('aria-busy')).toBe('true');
    detailsRequest().flush(leadDto());
    activitiesRequest().flush({ items: [] });
  });

  it('renders the lead details and the activity log in API order', async () => {
    const { fixture, element } = render();
    detailsRequest().flush(leadDto());
    activitiesRequest().flush({
      items: [
        entry({ type: 'Call', note: 'Left a voicemail.' }),
        entry({ type: 'Email', note: 'Sent the price guide.' }),
      ],
    });
    await settle(fixture);

    expect(element.querySelector('h1')?.textContent).toContain('Priya Raman');
    const facts = element.querySelector('dl')?.textContent ?? '';
    for (const text of [
      '+1 555 0163',
      'priya.raman@example.com',
      'Dental implant',
      'booking',
      'BK-20931',
      'No activity yet',
    ]) {
      expect(facts).toContain(text);
    }
    expect(element.querySelector('blockquote')?.textContent).toContain('Weekday mornings');

    const entries = Array.from(element.querySelectorAll('ol li'));
    expect(entries.map((li) => li.querySelector('p')?.textContent?.trim())).toEqual([
      'Left a voicemail.',
      'Sent the price guide.',
    ]);
    expect(entries[0].querySelector('time')?.getAttribute('datetime')).toBeTruthy();
  });

  it('shows who logged each entry before its time', async () => {
    const { fixture, element } = render();
    detailsRequest().flush(leadDto());
    activitiesRequest().flush({
      items: [entry({ authorName: 'Leo Martins' }), entry({ authorName: 'Maya Chen' })],
    });
    await settle(fixture);

    const authors = Array.from(element.querySelectorAll('ol li [data-author]'));
    expect(authors.map((author) => author.textContent?.trim())).toEqual([
      'Leo Martins',
      'Maya Chen',
    ]);
    const firstMeta = authors[0].parentElement?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
    expect(firstMeta).toMatch(/^Leo Martins · now · /);
  });

  describe('permissions', () => {
    const form = (element: HTMLElement) => element.querySelector('[data-form="activity"]');

    it('shows the activity form to a user who may log activities', async () => {
      const { fixture, element } = render(LEAD_ID, ALL);
      detailsRequest().flush(leadDto());
      activitiesRequest().flush({ items: [] });
      await settle(fixture);

      expect(form(element)).not.toBeNull();
    });

    it('shows the status control to a user who may change status', async () => {
      const { fixture, element } = render(LEAD_ID, ALL);
      detailsRequest().flush(leadDto({ status: 'Qualified' }));
      activitiesRequest().flush({ items: [] });
      await settle(fixture);

      expect(element.querySelector<HTMLSelectElement>('#lead-status')?.value).toBe('Qualified');
    });

    it('shows the log and the badge without the form or the status control to a read-only user', async () => {
      const { fixture, element } = render(LEAD_ID, ['leads:read']);
      detailsRequest().flush(leadDto());
      activitiesRequest().flush({ items: [entry({ note: 'Left a voicemail.' })] });
      await settle(fixture);

      expect(form(element)).toBeNull();
      expect(element.querySelector('#lead-status')).toBeNull();
      expect(element.querySelector('main p')?.textContent).toContain('Contacted');
      expect(element.querySelector('ol li p')?.textContent?.trim()).toBe('Left a voicemail.');
    });

    it('does not show the form while the current user is still loading', async () => {
      const { fixture, element } = render(LEAD_ID, null);
      detailsRequest().flush(leadDto());
      activitiesRequest().flush({ items: [] });
      fixture.detectChanges();
      TestBed.tick();

      expect(form(element)).toBeNull();
      flushMe(ALL);
      await settle(fixture);
      expect(form(element)).not.toBeNull();
    });

    it('shows the no-access state, without Retry, when reading the lead is forbidden', async () => {
      const { fixture, element } = render();
      detailsRequest().flush(null, { status: 403, statusText: 'Forbidden' });
      activitiesRequest().flush(null, { status: 403, statusText: 'Forbidden' });
      await settle(fixture);

      const denied = element.querySelector('main [data-state="denied"]');
      expect(denied?.getAttribute('role')).toBe('alert');
      expect(denied?.textContent).toContain("You don't have access to leads");
      expect(denied?.querySelector('button')).toBeNull();
      expect(element.querySelector('main [data-state="error"]')).toBeNull();
      expect(element.querySelector('[data-section="activity"]')).toBeNull();
    });
  });

  it('renders a status entry with both badges, its author, and its note', async () => {
    const { fixture, element } = render();
    detailsRequest().flush(leadDto());
    activitiesRequest().flush({
      items: [
        entry({
          type: 'StatusChange',
          note: 'after first contact',
          fromStatus: 'New',
          toStatus: 'Contacted',
        }),
        entry({ type: 'Email', note: 'Sent the price guide.' }),
      ],
    });
    await settle(fixture);

    const items = element.querySelectorAll('ol li');
    const status = items[0];
    expect(status.getAttribute('data-entry')).toBe('status-change');
    expect(status.querySelector('[aria-hidden="true"]')?.textContent?.trim()).toBe('→');
    const change = status.querySelector('[data-change]')?.textContent?.replace(/\s+/g, ' ').trim();
    expect(change).toBe('Status changed from New to Contacted');
    const badges = Array.from(status.querySelectorAll('[data-change] span'));
    expect(badges.map((badge) => badge.className)).toEqual([
      expect.stringContaining('bg-status-new-bg'),
      expect.stringContaining('bg-status-contacted-bg'),
    ]);
    const meta = status.querySelector('[data-author]')?.parentElement?.textContent;
    expect(meta?.replace(/\s+/g, ' ').trim()).toMatch(/^Maya Chen · after first contact · now · /);
    expect(items[1].querySelector('p')?.textContent?.trim()).toBe('Sent the price guide.');
  });

  it('leaves the note out of a manual status entry', async () => {
    const { fixture, element } = render();
    detailsRequest().flush(leadDto());
    activitiesRequest().flush({
      items: [entry({ type: 'StatusChange', note: '', fromStatus: 'Contacted', toStatus: 'Lost' })],
    });
    await settle(fixture);

    const meta = element.querySelector('ol li [data-author]')?.parentElement?.textContent;
    expect(meta?.replace(/\s+/g, ' ').trim()).toMatch(/^Maya Chen · now · /);
    expect(element.querySelector('ol li [data-note]')).toBeNull();
  });

  it('omits the enquiry message when there is none', async () => {
    const { fixture, element } = render();
    detailsRequest().flush(leadDto({ message: null }));
    activitiesRequest().flush({ items: [] });
    await settle(fixture);

    expect(element.querySelector('[data-field="message"]')).toBeNull();
  });

  it('shows the empty activity state', async () => {
    const { fixture, element } = render();
    detailsRequest().flush(leadDto());
    activitiesRequest().flush({ items: [] });
    await settle(fixture);

    expect(element.querySelector('[data-state="activities-empty"]')?.textContent).toContain(
      'No activities yet',
    );
  });

  it('keeps the inbox query on the inbox links and in the side list', async () => {
    await TestBed.inject(Router).navigateByUrl('/?status=New&page=2');
    const fixture = TestBed.createComponent(LeadDetails);
    fixture.componentRef.setInput('id', LEAD_ID);
    fixture.detectChanges();
    TestBed.tick();
    const inbox = inboxRequest();
    expect(inbox.request.params.get('status')).toBe('New');
    expect(inbox.request.params.get('page')).toBe('2');
    inbox.flush({ ...emptyInbox, page: 2 });
    flushMe(ALL);
    detailsRequest().flush(null, { status: 404, statusText: 'Not Found' });
    activitiesRequest().flush(null, { status: 404, statusText: 'Not Found' });
    await settle(fixture);

    const element = fixture.nativeElement as HTMLElement;
    const back = Array.from(element.querySelectorAll<HTMLAnchorElement>('main a')).map((a) => [
      a.textContent?.trim(),
      a.getAttribute('href'),
    ]);
    expect(back).toEqual([
      ['← Inbox', '/leads?status=New&page=2'],
      ['inbox', '/leads?status=New&page=2'],
    ]);
  });

  it('shows not found, and no activity section, when the lead does not exist', async () => {
    const { fixture, element } = render();
    detailsRequest().flush(null, { status: 404, statusText: 'Not Found' });
    activitiesRequest().flush(null, { status: 404, statusText: 'Not Found' });
    await settle(fixture);

    expect(element.querySelector('[data-state="not-found"]')?.textContent).toContain(
      "This lead doesn't exist",
    );
    expect(element.querySelector('[data-state="error"]')).toBeNull();
    expect(element.querySelector('[data-section="activity"]')).toBeNull();
  });

  it('shows an error when the lead fails to load and retries on request', async () => {
    const { fixture, element } = render();
    detailsRequest().flush('boom', serverError);
    activitiesRequest().flush({ items: [] });
    await settle(fixture);

    const error = element.querySelector('[data-state="error"]');
    expect(error?.getAttribute('role')).toBe('alert');
    error?.querySelector('button')?.click();
    TestBed.tick();
    detailsRequest().flush(leadDto());
    await settle(fixture);

    expect(element.querySelector('[data-state="error"]')).toBeNull();
    expect(element.querySelector('h1')?.textContent).toContain('Priya Raman');
  });

  it('shows an activity error beside the details and retries only the activities', async () => {
    const { fixture, element } = render();
    detailsRequest().flush(leadDto());
    activitiesRequest().flush('boom', serverError);
    await settle(fixture);

    const error = element.querySelector('[data-state="activities-error"]');
    expect(error?.getAttribute('role')).toBe('alert');
    expect(element.querySelector('h1')?.textContent).toContain('Priya Raman');

    error?.querySelector('button')?.click();
    TestBed.tick();
    activitiesRequest().flush({ items: [entry({ note: 'Booked a consultation.' })] });
    await settle(fixture);

    expect(element.querySelector('[data-state="activities-error"]')).toBeNull();
    expect(element.querySelector('ol li p')?.textContent).toContain('Booked a consultation.');
  });

  it('requests the new lead when the id changes', async () => {
    const { fixture, element } = render();
    detailsRequest().flush(leadDto());
    activitiesRequest().flush({ items: [] });
    await settle(fixture);

    const otherId = '0193a6b2-0000-7000-8000-000000000002';
    fixture.componentRef.setInput('id', otherId);
    fixture.detectChanges();
    TestBed.tick();
    detailsRequest(otherId).flush(leadDto({ id: otherId, fullName: 'Grace Liu' }));
    activitiesRequest(otherId).flush({ items: [] });
    await settle(fixture);

    expect(element.querySelector('h1')?.textContent).toContain('Grace Liu');
  });

  describe('logging an activity', () => {
    async function loaded(lead = leadDto(), items: ActivityLogEntry[] = []) {
      const rendered = render();
      detailsRequest().flush(lead);
      activitiesRequest().flush({ items });
      await settle(rendered.fixture);
      return rendered;
    }

    /** Fills and submits the inline form, then confirms the save with `saved` as the server's 201 body. */
    async function save(
      fixture: ComponentFixture<LeadDetails>,
      element: HTMLElement,
      saved: ActivityLogEntry,
    ) {
      const note = element.querySelector<HTMLTextAreaElement>('#activity-note')!;
      note.value = saved.note;
      note.dispatchEvent(new Event('input'));
      element
        .querySelector<HTMLButtonElement>('[data-form="activity"] button[type="submit"]')!
        .click();
      await settle(fixture);
      http
        .expectOne({ method: 'POST', url: `/api/leads/${LEAD_ID}/activities` })
        .flush(saved, { status: 201, statusText: 'Created' });
      // Not whenStable(): a save that reloads the log leaves a request pending.
      fixture.detectChanges();
      TestBed.tick();
    }

    const notes = (element: HTMLElement) =>
      Array.from(element.querySelectorAll('ol li p')).map((p) => p.textContent?.trim());
    const lastActivity = (element: HTMLElement) =>
      element.querySelector('[data-field="last-activity"] time')?.getAttribute('datetime');

    it('shows the form once the details load', async () => {
      const { element } = await loaded();
      expect(element.querySelector('[data-form="activity"]')).not.toBeNull();
    });

    it('does not show the form when the lead does not exist', async () => {
      const { fixture, element } = render();
      detailsRequest().flush(null, { status: 404, statusText: 'Not Found' });
      activitiesRequest().flush(null, { status: 404, statusText: 'Not Found' });
      await settle(fixture);

      expect(element.querySelector('[data-form="activity"]')).toBeNull();
    });

    it('reloads the lead and the log after a save, and marks the saved entry', async () => {
      const { fixture, element } = await loaded(leadDto({ status: 'New' }), [
        entry({ type: 'Note', note: 'Prefers mornings.' }),
      ]);

      const saved = entry({ note: 'Left a voicemail.', occurredAt: '2026-12-05T09:20:00+00:00' });
      await save(fixture, element, saved);
      // The side list asks again too, so its badge and follow-up marker catch up.
      inboxRequest().flush(emptyInbox);
      detailsRequest().flush(
        leadDto({ status: 'Contacted', lastActivityAt: saved.occurredAt, version: 42 }),
      );
      activitiesRequest().flush({
        items: [
          entry({
            type: 'StatusChange',
            note: 'after first contact',
            fromStatus: 'New',
            toStatus: 'Contacted',
            occurredAt: saved.occurredAt,
          }),
          saved,
          entry({
            type: 'Note',
            note: 'Prefers mornings.',
            occurredAt: '2026-12-05T08:00:00+00:00',
          }),
        ],
      });
      await settle(fixture);

      expect(element.querySelector('ol li')?.getAttribute('data-entry')).toBe('status-change');
      expect(notes(element)).toEqual(['Left a voicemail.', 'Prefers mornings.']);
      const savedItems = element.querySelectorAll('ol li [data-saved]');
      expect(savedItems).toHaveLength(1);
      expect(savedItems[0].closest('li')?.querySelector('p')?.textContent).toContain(
        'Left a voicemail.',
      );
      expect(lastActivity(element)).toBe('2026-12-05T09:20:00+00:00');
      expect(element.querySelector('main p')?.textContent).toContain('Contacted');
    });

    it('reloads the lead and the log after a status change', async () => {
      const { fixture, element } = await loaded(leadDto({ status: 'Contacted', version: 41 }));

      const select = element.querySelector<HTMLSelectElement>('#lead-status')!;
      select.value = 'Qualified';
      select.dispatchEvent(new Event('change'));
      await settle(fixture);
      element.querySelector<HTMLButtonElement>('[data-form="status"] button')!.click();
      await settle(fixture);
      http
        .expectOne({ method: 'PATCH', url: `/api/leads/${LEAD_ID}/status` })
        .flush(leadDto({ status: 'Qualified', version: 42 }));
      fixture.detectChanges();
      TestBed.tick();

      inboxRequest().flush(emptyInbox);
      detailsRequest().flush(leadDto({ status: 'Qualified', version: 42 }));
      activitiesRequest().flush({
        items: [
          entry({ type: 'StatusChange', note: '', fromStatus: 'Contacted', toStatus: 'Qualified' }),
        ],
      });
      await settle(fixture);

      expect(element.querySelector('main p')?.textContent).toContain('Qualified');
      expect(element.querySelector('[data-change]')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
        'Status changed from Contacted to Qualified',
      );
      expect(element.querySelector('[role="status"]')?.textContent).toContain('Status updated');
      expect(element.querySelector('ol li [data-saved]')).toBeNull();
    });

    it('reloads the log when it had failed to load', async () => {
      const { fixture, element } = render();
      detailsRequest().flush(leadDto());
      activitiesRequest().flush('boom', serverError);
      await settle(fixture);

      const saved = entry({ note: 'Called back.' });
      await save(fixture, element, saved);
      inboxRequest().flush(emptyInbox);
      detailsRequest().flush(leadDto());
      activitiesRequest().flush({ items: [saved] });
      await settle(fixture);

      expect(element.querySelector('[data-state="activities-error"]')).toBeNull();
      expect(notes(element)).toEqual(['Called back.']);
    });
  });
});
