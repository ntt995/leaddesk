import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivityLogEntry } from '../leads-api';
import { ActivityForm } from './activity-form';

const LEAD_ID = '0193a6b2-0000-7000-8000-000000000001';
const OTHER_ID = '0193a6b2-0000-7000-8000-000000000002';

const savedEntry: ActivityLogEntry = {
  id: '0193a6b2-0000-7000-8000-0000000000aa',
  type: 'Email',
  note: 'Sent the price guide.',
  occurredAt: '2026-12-05T09:20:00+00:00',
  authorName: 'Maya Chen',
  fromStatus: null,
  toStatus: null,
};

describe('ActivityForm', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<ActivityForm>;
  let element: HTMLElement;
  let emitted: ActivityLogEntry[];

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [ActivityForm],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ActivityForm);
    fixture.componentRef.setInput('leadId', LEAD_ID);
    emitted = [];
    fixture.componentInstance.saved.subscribe((entry) => emitted.push(entry));
    element = fixture.nativeElement as HTMLElement;
    await settle();
  });

  afterEach(() => http.verify());

  async function settle() {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const select = () => element.querySelector<HTMLSelectElement>('#activity-type')!;
  const occurredAt = () => element.querySelector<HTMLInputElement>('#activity-occurred-at')!;
  const note = () => element.querySelector<HTMLTextAreaElement>('#activity-note')!;
  const button = () => element.querySelector<HTMLButtonElement>('button[type="submit"]')!;
  const status = () => element.querySelector('[role="status"]')!.textContent!.trim();
  const postRequest = (id = LEAD_ID) => http.expectOne({ method: 'POST', url: `/api/leads/${id}/activities` });

  function type(field: HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement, value: string) {
    field.value = value;
    field.dispatchEvent(new Event(field instanceof HTMLSelectElement ? 'change' : 'input'));
  }

  async function submit() {
    button().click();
    await settle();
  }

  it('labels every field and defaults to Call, now, and an empty note', () => {
    for (const id of ['activity-type', 'activity-occurred-at', 'activity-note']) {
      expect(element.querySelector(`label[for="${id}"]`)).not.toBeNull();
    }
    expect(select().value).toBe('Call');
    expect(occurredAt().value).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/);
    expect(note().value).toBe('');
    expect(note().getAttribute('maxlength')).toBe('2000');
  });

  describe('occurred-at', () => {
    // Fake only Date: Angular's scheduling keeps real timers.
    beforeEach(() => vi.useFakeTimers({ toFake: ['Date'] }));
    afterEach(() => vi.useRealTimers());

    async function openAt(time: Date) {
      vi.setSystemTime(time);
      fixture.componentRef.setInput('leadId', OTHER_ID); // a lead change resets the form at `time`
      await settle();
    }

    it('sends the time of saving when left untouched, not the time the form opened', async () => {
      await openAt(new Date(2026, 11, 6, 9, 0));
      expect(occurredAt().value).toBe('2026-12-06T09:00');

      vi.setSystemTime(new Date(2026, 11, 6, 9, 10, 30));
      type(note(), 'Called back.');
      await submit();

      expect(postRequest(OTHER_ID).request.body.occurredAt).toBe(
        new Date(2026, 11, 6, 9, 10, 30).toISOString(),
      );
      expect(occurredAt().value).toBe('2026-12-06T09:10');
    });

    it('sends the edited time when the user changed it', async () => {
      await openAt(new Date(2026, 11, 6, 9, 0));
      type(occurredAt(), '2026-12-06T08:30');

      vi.setSystemTime(new Date(2026, 11, 6, 9, 10));
      type(note(), 'Called back.');
      await submit();

      expect(postRequest(OTHER_ID).request.body.occurredAt).toBe(
        new Date(2026, 11, 6, 8, 30).toISOString(),
      );
    });
  });

  it('sends nothing for a blank note, shows a linked error, and focuses the note', async () => {
    type(note(), '   ');
    await submit();

    http.expectNone(`/api/leads/${LEAD_ID}/activities`);
    expect(note().getAttribute('aria-invalid')).toBe('true');
    const errorId = note().getAttribute('aria-describedby')!;
    expect(element.querySelector(`#${errorId}`)?.textContent).toContain('Enter a note.');
    expect(document.activeElement).toBe(note());

    type(note(), 'Called back.');
    await settle();
    expect(note().hasAttribute('aria-invalid')).toBe(false);
    expect(element.querySelector(`#${errorId}`)).toBeNull();
  });

  it('sends nothing without an occurred-at time and focuses that field first', async () => {
    type(occurredAt(), '');
    await submit();

    http.expectNone(`/api/leads/${LEAD_ID}/activities`);
    expect(occurredAt().getAttribute('aria-invalid')).toBe('true');
    expect(element.querySelector('#activity-occurred-at-error')?.textContent).toContain(
      'Enter when it happened.',
    );
    expect(document.activeElement).toBe(occurredAt());
  });

  it('posts the trimmed note and an ISO occurred-at, and disables the form while saving', async () => {
    type(select(), 'Email');
    type(occurredAt(), '2026-12-05T09:20');
    type(note(), '  Sent the price guide.  ');
    await submit();

    const request = postRequest();
    expect(request.request.body).toEqual({
      type: 'Email',
      note: 'Sent the price guide.',
      occurredAt: new Date('2026-12-05T09:20').toISOString(),
    });
    expect(button().getAttribute('aria-disabled')).toBe('true');
    expect(note().disabled).toBe(true);

    button().click();
    await settle();
    // A second click while saving sends nothing more: http.verify() in afterEach fails on a duplicate.
    expect(element.querySelector('form')?.getAttribute('aria-busy')).toBe('true');
    expect(status()).toBe('Saving…');

    request.flush(savedEntry, { status: 201, statusText: 'Created' });
  });

  it('emits the confirmed entry, resets the form, and announces the save', async () => {
    type(select(), 'Email');
    type(note(), 'Sent the price guide.');
    await submit();
    expect(emitted).toEqual([]);

    postRequest().flush(savedEntry, { status: 201, statusText: 'Created' });
    await settle();

    expect(emitted).toEqual([savedEntry]);
    expect(select().value).toBe('Call');
    expect(note().value).toBe('');
    expect(note().disabled).toBe(false);
    expect(status()).toBe('Activity saved');
  });

  it('says the account may not log, keeps the note, and does not offer Try again on a 403', async () => {
    type(note(), 'Called back.');
    await submit();

    postRequest().flush(null, { status: 403, statusText: 'Forbidden' });
    await settle();

    expect(emitted).toEqual([]);
    const alert = element.querySelector('[role="alert"]')?.textContent ?? '';
    expect(alert).toContain("This activity wasn't saved.");
    expect(alert).toContain("Your account isn't allowed to log activities.");
    expect(alert).not.toContain('Check your connection');
    expect(note().value).toBe('Called back.');
    expect(button().textContent?.trim()).toBe('Save activity');
  });

  it('keeps the note and offers Try again when the save fails', async () => {
    type(note(), 'Called back.');
    await submit();

    postRequest().flush(null, { status: 500, statusText: 'Server Error' });
    await settle();

    expect(emitted).toEqual([]);
    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      "This activity wasn't saved.",
    );
    expect(note().value).toBe('Called back.');
    expect(note().disabled).toBe(false);
    expect(button().textContent?.trim()).toBe('Try again');

    await submit();
    expect(element.querySelector('[role="alert"]')).toBeNull();
    postRequest().flush(savedEntry, { status: 201, statusText: 'Created' });
    await settle();
    expect(emitted).toEqual([savedEntry]);
  });

  it('resets for another lead and drops the unfinished request for the previous one', async () => {
    type(note(), 'Called back.');
    await submit();
    const request = postRequest();

    fixture.componentRef.setInput('leadId', OTHER_ID);
    await settle();

    expect(request.cancelled).toBe(true);
    expect(emitted).toEqual([]);
    expect(note().value).toBe('');
    expect(note().disabled).toBe(false);
    expect(button().hasAttribute('aria-disabled')).toBe(false);
  });

  it('keeps keyboard focus on the submit button through a save', async () => {
    type(note(), 'Called back.');
    button().focus();
    await submit();
    expect(document.activeElement).toBe(button());

    postRequest().flush(savedEntry, { status: 201, statusText: 'Created' });
    await settle();

    expect(document.activeElement).toBe(button());
  });
});
