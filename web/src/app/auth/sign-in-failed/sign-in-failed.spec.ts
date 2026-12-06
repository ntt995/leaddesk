import { TestBed } from '@angular/core/testing';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { SignInFailed } from './sign-in-failed';

describe('SignInFailed', () => {
  it('explains the failure and starts sign-in again on request', async () => {
    const authorize = vi.fn();
    TestBed.configureTestingModule({
      imports: [SignInFailed],
      providers: [{ provide: OidcSecurityService, useValue: { authorize } }],
    });
    const fixture = TestBed.createComponent(SignInFailed);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('[role="alert"] h1')?.textContent).toContain(
      "Sign-in didn't complete",
    );
    element.querySelector('button')!.click();

    expect(authorize).toHaveBeenCalledOnce();
  });
});
