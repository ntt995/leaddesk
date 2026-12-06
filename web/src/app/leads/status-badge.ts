import { LeadStatus } from './leads-api';

/** Quiet badge colours per status; the badge always shows the status text too. */
export const STATUS_BADGE: Record<LeadStatus, string> = {
  New: 'bg-status-new-bg text-status-new-text',
  Contacted: 'bg-status-contacted-bg text-status-contacted-text',
  Qualified: 'bg-status-qualified-bg text-status-qualified-text',
  Booked: 'bg-status-booked-bg text-status-booked-text',
  Lost: 'bg-status-lost-bg text-status-lost-text',
};
