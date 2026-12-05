import { exactDateTime, relativeTime } from './format-date';

describe('relativeTime', () => {
  const now = new Date('2026-12-05T10:00:00Z');
  const ago = (seconds: number) => new Date(now.getTime() - seconds * 1000);

  it('says now for the last few seconds', () => {
    expect(relativeTime(ago(10), now, 'en')).toBe('now');
  });

  it('uses minutes under an hour', () => {
    expect(relativeTime(ago(12 * 60), now, 'en')).toBe('12 minutes ago');
  });

  it('uses hours under a day', () => {
    expect(relativeTime(ago(3 * 3600), now, 'en')).toBe('3 hours ago');
  });

  it('uses days under a month, with yesterday for one day', () => {
    expect(relativeTime(ago(24 * 3600), now, 'en')).toBe('yesterday');
    expect(relativeTime(ago(5 * 24 * 3600), now, 'en')).toBe('5 days ago');
  });

  it('uses months and years for older dates', () => {
    expect(relativeTime(ago(90 * 24 * 3600), now, 'en')).toBe('3 months ago');
    expect(relativeTime(ago(800 * 24 * 3600), now, 'en')).toBe('2 years ago');
  });
});

describe('exactDateTime', () => {
  it('shows day, month, year and time', () => {
    expect(exactDateTime(new Date('2026-12-05T09:48:00Z'), 'en-GB', 'UTC')).toBe(
      '5 Dec 2026, 09:48',
    );
  });
});
