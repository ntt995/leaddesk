const MINUTE = 60;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;
const MONTH = 30 * DAY;
const YEAR = 365 * DAY;

/** "12 minutes ago", "yesterday", "3 months ago". Pure: pass the current time in. */
export function relativeTime(date: Date, now: Date, locale?: string): string {
  const seconds = Math.round((date.getTime() - now.getTime()) / 1000);
  const abs = Math.abs(seconds);
  const format = new Intl.RelativeTimeFormat(locale, { numeric: 'auto' });

  if (abs < 45) return format.format(0, 'second');
  if (abs < HOUR) return format.format(Math.round(seconds / MINUTE), 'minute');
  if (abs < DAY) return format.format(Math.round(seconds / HOUR), 'hour');
  if (abs < MONTH) return format.format(Math.round(seconds / DAY), 'day');
  if (abs < YEAR) return format.format(Math.round(seconds / MONTH), 'month');
  return format.format(Math.round(seconds / YEAR), 'year');
}

/** "5 Dec 2026, 09:48" in the user's locale and time zone (overridable for tests). */
export function exactDateTime(date: Date, locale?: string, timeZone?: string): string {
  return new Intl.DateTimeFormat(locale, {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    timeZone,
  }).format(date);
}
