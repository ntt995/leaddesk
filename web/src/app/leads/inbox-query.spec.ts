import { convertToParamMap } from '@angular/router';
import { pageRange, parseInboxQuery, toQueryParams } from './inbox-query';

describe('parseInboxQuery', () => {
  const parse = (params: Record<string, string>) => parseInboxQuery(convertToParamMap(params));

  it('defaults to all statuses, no search and page 1', () => {
    expect(parse({})).toEqual({ status: null, q: '', page: 1 });
  });

  it('reads a known status, the search and the page', () => {
    expect(parse({ status: 'Booked', q: 'maria', page: '3' })).toEqual({
      status: 'Booked',
      q: 'maria',
      page: 3,
    });
  });

  it.each(['Pending', 'booked', ''])('treats status %j as all statuses', (status) => {
    expect(parse({ status }).status).toBeNull();
  });

  it.each(['0', 'abc', '-1', '2.5', '1e2', '10001', ''])('treats page %j as page 1', (page) => {
    expect(parse({ page }).page).toBe(1);
  });

  it('trims the search and cuts it to 100 characters', () => {
    expect(parse({ q: '  maria  ' }).q).toBe('maria');
    expect(parse({ q: 'a'.repeat(150) }).q).toBe('a'.repeat(100));
  });
});

describe('toQueryParams', () => {
  it('leaves out every default', () => {
    expect(toQueryParams({ status: null, q: '  ', page: 1 })).toEqual({});
  });

  it('writes the values that differ from the defaults', () => {
    expect(toQueryParams({ status: 'Lost', q: ' 555 ', page: 2 })).toEqual({
      status: 'Lost',
      q: '555',
      page: 2,
    });
  });
});

describe('pageRange', () => {
  it('describes a first, middle and last page', () => {
    expect(pageRange(1, 10, 10, 25)).toEqual({
      from: 1,
      to: 10,
      hasPrevious: false,
      hasNext: true,
      multiplePages: true,
    });
    expect(pageRange(2, 10, 10, 25)).toMatchObject({ from: 11, to: 20, hasPrevious: true, hasNext: true });
    expect(pageRange(3, 10, 5, 25)).toMatchObject({ from: 21, to: 25, hasPrevious: true, hasNext: false });
  });

  it('reports a single page', () => {
    expect(pageRange(1, 10, 4, 4)).toMatchObject({ multiplePages: false, hasNext: false });
  });
});
