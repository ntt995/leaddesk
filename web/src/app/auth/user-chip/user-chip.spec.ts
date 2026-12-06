import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { of } from 'rxjs';
import { CurrentUser } from '../current-user';
import { UserChip, initialsOf } from './user-chip';

const maya: CurrentUser = {
  id: '0193a6b2-0000-7000-8000-0000000000u1',
  displayName: 'Maya Chen',
  email: 'maya.chen@example.com',
  permissions: ['activities:log', 'leads:read'],
};

describe('UserChip', () => {
  let http: HttpTestingController;
  let logoff: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    logoff = vi.fn(() => of(null));
    TestBed.configureTestingModule({
      imports: [UserChip],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: OidcSecurityService, useValue: { logoff } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function render() {
    const fixture = TestBed.createComponent(UserChip);
    fixture.detectChanges();
    TestBed.tick();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  const signOutButton = (element: HTMLElement) =>
    Array.from(element.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Sign out');

  it('renders nothing while /api/me loads', () => {
    const { element } = render();

    expect(element.textContent?.trim()).toBe('');
    http.expectOne('/api/me').flush(maya);
  });

  it('renders the initials and name from /api/me, with Sign out', async () => {
    const { fixture, element } = render();
    http.expectOne('/api/me').flush(maya);
    await fixture.whenStable();

    const avatar = element.querySelector('[data-user] [aria-hidden="true"]');
    expect(avatar?.textContent?.trim()).toBe('MC');
    expect(element.querySelector('[data-user]')?.textContent).toContain('Maya Chen');
    expect(signOutButton(element)).toBeDefined();
  });

  it('signs out through the OIDC client', async () => {
    const { fixture, element } = render();
    http.expectOne('/api/me').flush(maya);
    await fixture.whenStable();

    signOutButton(element)!.click();

    expect(logoff).toHaveBeenCalledOnce();
  });

  it('shows only Sign out when /api/me fails', async () => {
    const { fixture, element } = render();
    http.expectOne('/api/me').flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(element.querySelector('[data-user]')).toBeNull();
    expect(signOutButton(element)).toBeDefined();
  });

  it('builds initials from the first and last words', () => {
    expect(initialsOf('Maya Chen')).toBe('MC');
    expect(initialsOf('  ana maría de souza ')).toBe('AS');
    expect(initialsOf('leo.martins')).toBe('L');
    expect(initialsOf('')).toBe('');
  });
});
