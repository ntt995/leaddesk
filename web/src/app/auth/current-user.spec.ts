import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { CurrentUserStore } from './current-user';

describe('CurrentUserStore', () => {
  let http: HttpTestingController;
  let store: CurrentUserStore;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(CurrentUserStore);
  });

  afterEach(() => http.verify());

  it('can do nothing until /api/me loads, then what its permissions allow', async () => {
    TestBed.tick();
    expect(store.can('leads:read')).toBe(false);

    http.expectOne('/api/me').flush({
      id: 'u1',
      displayName: 'Olivia Reed',
      email: null,
      permissions: ['leads:read'],
    });
    await TestBed.inject(ApplicationRef).whenStable();

    expect(store.can('leads:read')).toBe(true);
    expect(store.can('activities:log')).toBe(false);
  });

  it('can do nothing when /api/me fails', async () => {
    TestBed.tick();
    http.expectOne('/api/me').flush(null, { status: 500, statusText: 'Server Error' });
    await TestBed.inject(ApplicationRef).whenStable();

    expect(store.can('leads:read')).toBe(false);
  });
});
