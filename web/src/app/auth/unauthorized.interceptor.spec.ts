import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { AUTO_SIGN_IN_KEY, unauthorizedInterceptor } from './unauthorized.interceptor';

describe('unauthorizedInterceptor', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  let authorize: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    sessionStorage.clear();
    authorize = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([unauthorizedInterceptor])),
        provideHttpClientTesting(),
        { provide: OidcSecurityService, useValue: { authorize } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    client = TestBed.inject(HttpClient);
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  /** Sends a GET, answers it with `status`, and returns the status the caller saw. */
  function respond(url: string, status: number): { seen: () => number | undefined } {
    let seen: number | undefined;
    client.get(url).subscribe({ error: (e: { status: number }) => (seen = e.status) });
    http.expectOne(url).flush(null, { status, statusText: 'Error' });
    return { seen: () => seen };
  }

  it('starts sign-in once on a 401 from the API and still passes the error on', () => {
    const first = respond('/api/leads', 401);
    const second = respond('/api/me', 401);

    expect(authorize).toHaveBeenCalledOnce();
    expect(first.seen()).toBe(401);
    expect(second.seen()).toBe(401);
  });

  it('does not start sign-in again within a minute of the last automatic start', () => {
    sessionStorage.setItem(AUTO_SIGN_IN_KEY, String(Date.now() - 30_000));

    const response = respond('/api/leads', 401);

    expect(authorize).not.toHaveBeenCalled();
    expect(response.seen()).toBe(401);
  });

  it('starts sign-in again once the last automatic start is over a minute old', () => {
    sessionStorage.setItem(AUTO_SIGN_IN_KEY, String(Date.now() - 61_000));

    respond('/api/leads', 401);

    expect(authorize).toHaveBeenCalledOnce();
  });

  it('ignores other errors and 401s from outside the API', () => {
    respond('/api/leads', 500);
    respond('/apiary/stats', 401);
    respond('http://localhost:8080/realms/leaddesk/protocol/openid-connect/token', 401);

    expect(authorize).not.toHaveBeenCalled();
  });
});
