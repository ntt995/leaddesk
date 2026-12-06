import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { App } from './app';

describe('App', () => {
  const authenticated = signal({ isAuthenticated: true, allConfigsAuthenticated: [] });

  beforeEach(async () => {
    authenticated.set({ isAuthenticated: true, allConfigsAuthenticated: [] });
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: OidcSecurityService, useValue: { authenticated } },
      ],
    }).compileComponents();
  });

  it('renders the LeadDesk header with an Inbox link and the signed-in user', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    TestBed.tick();
    TestBed.inject(HttpTestingController)
      .expectOne('/api/me')
      .flush({ id: 'u1', displayName: 'Maya Chen', email: null, permissions: ['leads:read'] });
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;

    expect(compiled.querySelector('header')?.textContent).toContain('LeadDesk');
    expect(compiled.querySelector('nav a')?.getAttribute('href')).toBe('/leads');
    expect(compiled.querySelector('header app-user-chip')?.textContent).toContain('Maya Chen');
  });

  it('does not render the user chip, or call /api/me, while signed out', async () => {
    authenticated.set({ isAuthenticated: false, allConfigsAuthenticated: [] });
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('app-user-chip')).toBeNull();
    TestBed.inject(HttpTestingController).expectNone('/api/me');
  });
});
