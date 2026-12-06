import { exactDateTime, relativeTime, toDateTimeLocal } from './format-date';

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

describe('toDateTimeLocal', () => {
  it('formats local time with zero padding, to the minute', () => {
    // Month is zero-based: 0 is January. Built from local parts, so read back in local time.
    expect(toDateTimeLocal(new Date(2026, 0, 5, 7, 3, 59))).toBe('2026-01-05T07:03');
  });

  it('round-trips through the Date parser as the same local minute', () => {
    const date = new Date(2026, 11, 31, 23, 45);
    expect(new Date(toDateTimeLocal(date)).getTime()).toBe(date.getTime());
  });
});
