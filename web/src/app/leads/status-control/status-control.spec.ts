import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { LeadStatus } from '../leads-api';
import { StatusControl } from './status-control';

const LEAD_ID = '0193a6b2-0000-7000-8000-000000000001';
const OTHER_ID = '0193a6b2-0000-7000-8000-000000000002';

describe('StatusControl', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<StatusControl>;
  let element: HTMLElement;
  let changes: number;

  async function settle() {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  async function render(status: LeadStatus = 'Contacted', version = 41) {
    TestBed.configureTestingModule({
      imports: [StatusControl],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(StatusControl);
    fixture.componentRef.setInput('lead', { id: LEAD_ID, status, version });
    changes = 0;
    fixture.componentInstance.changed.subscribe(() => changes++);
    element = fixture.nativeElement as HTMLElement;
    await settle();
  }

  afterEach(() => http.verify());

  const select = () => element.querySelector<HTMLSelectElement>('#lead-status')!;
  const option = (status: LeadStatus) =>
    element.querySelector<HTMLOptionElement>(`#lead-status option[value="${status}"]`)!;
  const button = () => element.querySelector<HTMLButtonElement>('button[type="submit"]')!;
  const status = () => element.querySelector('[role="status"]')!.textContent!.trim();
  const alert = () => element.querySelector('[role="alert"]');
  const patchRequest = () =>
    http.expectOne({ method: 'PATCH', url: `/api/leads/${LEAD_ID}/status` });

  async function choose(value: LeadStatus) {
    select().value = value;
    select().dispatchEvent(new Event('change'));
    await settle();
  }

  async function chooseAndUpdate(value: LeadStatus) {
    await choose(value);
    button().click();
    await settle();
  }

  it('labels a select of the five statuses showing the current one', async () => {
    await render('Qualified');

    expect(element.querySelector('label[for="lead-status"]')?.textContent).toContain('Status');
    expect(Array.from(select().options).map((o) => o.value)).toEqual([
      'New',
      'Contacted',
      'Qualified',
      'Booked',
      'Lost',
    ]);
    expect(select().value).toBe('Qualified');
  });

  it('disables New unless the lead is New', async () => {
    await render('Contacted');
    expect(option('New').disabled).toBe(true);
    expect(option('Lost').disabled).toBe(false);

    fixture.componentRef.setInput('lead', { id: OTHER_ID, status: 'New', version: 7 });
    await settle();
    expect(option('New').disabled).toBe(false);
  });

  it('keeps the button aria-disabled, sending nothing, until the choice differs', async () => {
    await render('Contacted');
    expect(button().getAttribute('aria-disabled')).toBe('true');
    button().click();
    await settle();
    http.expectNone(`/api/leads/${LEAD_ID}/status`);

    await choose('Booked');
    expect(button().getAttribute('aria-disabled')).toBeNull();
    // Choosing alone sends nothing: only the button does.
    http.expectNone(`/api/leads/${LEAD_ID}/status`);
  });

  it('sends the chosen status with the loaded version, and shows the saving state', async () => {
    await render('Contacted', 41);
    await chooseAndUpdate('Qualified');

    const request = patchRequest();
    expect(request.request.body).toEqual({ status: 'Qualified', version: 41 });
    expect(button().textContent).toContain('Updating…');
    expect(button().getAttribute('aria-disabled')).toBe('true');
    expect(button().disabled).toBe(false);
    expect(select().disabled).toBe(true);

    // A second press while saving sends nothing more.
    button().click();
    await settle();
    request.flush({ id: LEAD_ID, status: 'Qualified', version: 42 });
  });

  it('announces success and asks the page to reload', async () => {
    await render();
    await chooseAndUpdate('Qualified');

    patchRequest().flush({ id: LEAD_ID, status: 'Qualified', version: 42 });
    await settle();

    expect(changes).toBe(1);
    expect(status()).toBe('Status updated');
    expect(alert()).toBeNull();
    expect(select().disabled).toBe(false);

    // The reloaded lead keeps the announcement and shows its new status.
    fixture.componentRef.setInput('lead', { id: LEAD_ID, status: 'Qualified', version: 42 });
    await settle();
    expect(status()).toBe('Status updated');
    expect(select().value).toBe('Qualified');
    expect(button().getAttribute('aria-disabled')).toBe('true');
  });

  it('shows the conflict alert on 409 and asks the page to reload', async () => {
    await render();
    await chooseAndUpdate('Lost');

    patchRequest().flush(null, { status: 409, statusText: 'Conflict' });
    await settle();

    expect(alert()?.textContent).toContain('Someone changed this lead since you opened it.');
    expect(changes).toBe(1);

    // The reload brings the latest status; the alert stays and the choice follows the lead.
    fixture.componentRef.setInput('lead', { id: LEAD_ID, status: 'Booked', version: 50 });
    await settle();
    expect(alert()?.textContent).toContain('choose again if needed');
    expect(select().value).toBe('Booked');
  });

  it('shows the denied alert on 403 without reloading', async () => {
    await render();
    await chooseAndUpdate('Lost');

    patchRequest().flush(null, { status: 403, statusText: 'Forbidden' });
    await settle();

    expect(alert()?.textContent).toContain("Your account isn't allowed to change status.");
    expect(changes).toBe(0);
  });

  it('shows the retry alert on any other error and keeps the choice', async () => {
    await render();
    await chooseAndUpdate('Lost');

    patchRequest().flush('boom', { status: 500, statusText: 'Server Error' });
    await settle();

    expect(alert()?.textContent).toContain("The status wasn't changed. Try again.");
    expect(changes).toBe(0);
    expect(select().value).toBe('Lost');
    expect(select().disabled).toBe(false);
    expect(button().getAttribute('aria-disabled')).toBeNull();
  });

  it('resets the choice and the outcome for a new lead', async () => {
    await render();
    await chooseAndUpdate('Lost');
    patchRequest().flush('boom', { status: 500, statusText: 'Server Error' });
    await settle();
    await choose('Booked');

    fixture.componentRef.setInput('lead', { id: OTHER_ID, status: 'Qualified', version: 3 });
    await settle();

    expect(select().value).toBe('Qualified');
    expect(alert()).toBeNull();
    expect(button().getAttribute('aria-disabled')).toBe('true');
  });
});
