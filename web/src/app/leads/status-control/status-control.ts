import {
  Component,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  untracked,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Subscription } from 'rxjs';
import { LEAD_STATUSES, LeadDetails, LeadStatus, LeadsApi } from '../leads-api';
import { isForbidden } from '../../shared/http-errors';

type Outcome = 'updated' | 'conflict' | 'denied' | 'failed';

/**
 * The lead's status picker. The change is sent only from the button, so arrow keys in the select
 * never send requests. Emits `changed` when the page should reload the lead and its log.
 */
@Component({
  selector: 'app-status-control',
  templateUrl: './status-control.html',
  host: { class: 'flex flex-col items-end gap-2' },
})
export class StatusControl {
  readonly lead = input.required<Pick<LeadDetails, 'id' | 'status' | 'version'>>();
  readonly changed = output<void>();

  private readonly api = inject(LeadsApi);
  private readonly leadId = computed(() => this.lead().id);
  private request?: Subscription;

  protected readonly statuses = LEAD_STATUSES;
  /** A new lead, or a new status from the API, resets the choice. */
  protected readonly choice = linkedSignal<LeadStatus>(() => this.lead().status);
  protected readonly saving = signal(false);
  /** Kept across the reload a change triggers; cleared on another lead or the next attempt. */
  protected readonly outcome = linkedSignal<string, Outcome | null>({
    source: this.leadId,
    computation: () => null,
  });
  protected readonly unchanged = computed(() => this.choice() === this.lead().status);

  constructor() {
    // An unfinished request for the previous lead is dropped.
    effect(() => {
      this.leadId();
      untracked(() => {
        this.request?.unsubscribe();
        this.request = undefined;
        this.saving.set(false);
      });
    });
  }

  protected choose(event: Event): void {
    this.choice.set((event.target as HTMLSelectElement).value as LeadStatus);
  }

  protected update(): void {
    if (this.saving() || this.unchanged()) return;
    const { id, version } = this.lead();
    this.saving.set(true);
    this.outcome.set(null);
    this.request = this.api.changeStatus(id, { status: this.choice(), version }).subscribe({
      next: () => this.finish('updated'),
      error: (error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 409) {
          this.finish('conflict');
        } else {
          this.request = undefined;
          this.saving.set(false);
          this.outcome.set(isForbidden(error) ? 'denied' : 'failed');
        }
      },
    });
  }

  /** The lead changed on the server (by this user or someone else): show the outcome and reload. */
  private finish(outcome: 'updated' | 'conflict'): void {
    this.request = undefined;
    this.saving.set(false);
    this.outcome.set(outcome);
    this.changed.emit();
  }
}
