import { HttpErrorResponse } from '@angular/common/http';
import { isForbidden } from './http-errors';

describe('isForbidden', () => {
  it('is true only for an HTTP 403', () => {
    expect(isForbidden(new HttpErrorResponse({ status: 403 }))).toBe(true);
    expect(isForbidden(new HttpErrorResponse({ status: 401 }))).toBe(false);
    expect(isForbidden(new HttpErrorResponse({ status: 500 }))).toBe(false);
    expect(isForbidden(new Error('403'))).toBe(false);
    expect(isForbidden(undefined)).toBe(false);
  });
});
