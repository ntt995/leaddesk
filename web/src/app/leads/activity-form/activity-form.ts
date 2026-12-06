import {
  Component,
  DOCUMENT,
  ElementRef,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { Subscription } from 'rxjs';
import {
  ACTIVITY_TYPES,
  ActivityLogEntry,
  ActivityType,
  LeadsApi,
  NOTE_MAX_LENGTH,
} from '../leads-api';
import { toDateTimeLocal } from '../../shared/format-date';
import { isForbidden } from '../../shared/http-errors';

const notBlank = (control: AbstractControl<string>): ValidationErrors | null =>
  control.value.trim() ? null : { blank: true };

const validDateTime = (control: AbstractControl<string>): ValidationErrors | null =>
  control.value && !Number.isNaN(new Date(control.value).getTime()) ? null : { dateTime: true };

/** Inline form at the top of a lead's activity log. Emits `saved` only after the server confirms. */
@Component({
  selector: 'app-activity-form',
  imports: [ReactiveFormsModule],
  templateUrl: './activity-form.html',
})
export class ActivityForm {
  readonly leadId = input.required<string>();
  readonly saved = output<ActivityLogEntry>();

  private readonly api = inject(LeadsApi);
  private readonly document = inject(DOCUMENT);
  private readonly submitButton = viewChild.required<ElementRef<HTMLButtonElement>>('submitButton');
  private readonly occurredAtInput = viewChild.required<ElementRef<HTMLInputElement>>('occurredAtInput');
  private readonly noteInput = viewChild.required<ElementRef<HTMLTextAreaElement>>('noteInput');
  private request?: Subscription;

  protected readonly types = ACTIVITY_TYPES;
  protected readonly noteMaxLength = NOTE_MAX_LENGTH;

  protected readonly form = new FormGroup({
    type: new FormControl<ActivityType>('Call', { nonNullable: true }),
    occurredAt: new FormControl('', { nonNullable: true, validators: [validDateTime] }),
    note: new FormControl('', {
      nonNullable: true,
      validators: [notBlank, Validators.maxLength(NOTE_MAX_LENGTH)],
    }),
  });

  /** Errors show only after a submit attempt, and each clears as soon as its field is valid. */
  protected readonly submitted = signal(false);
  protected readonly saving = signal(false);
  protected readonly failed = signal(false);
  /** The save failed with 403: retrying cannot help. */
  protected readonly denied = signal(false);
  protected readonly justSaved = signal(false);

  constructor() {
    // A new lead gets a fresh form; an unfinished request for the old lead is dropped.
    effect(() => {
      this.leadId();
      untracked(() => this.reset());
    });
  }

  protected showError(name: 'occurredAt' | 'note'): boolean {
    return this.submitted() && this.form.controls[name].invalid;
  }

  protected submit(): void {
    if (this.saving()) return;
    this.submitted.set(true);
    this.failed.set(false);
    this.denied.set(false);
    this.justSaved.set(false);

    const { occurredAt, note } = this.form.controls;
    if (occurredAt.invalid || note.invalid) {
      (occurredAt.invalid ? this.occurredAtInput() : this.noteInput()).nativeElement.focus();
      return;
    }

    // Untouched, occurred-at means "now": the time of saving (to the second), not when the form opened.
    let when = new Date(occurredAt.value);
    if (occurredAt.pristine) {
      when = new Date();
      occurredAt.setValue(toDateTimeLocal(when));
    }

    const value = this.form.getRawValue();
    this.saving.set(true);
    this.form.disable();
    this.request = this.api
      .logActivity(this.leadId(), {
        type: value.type,
        note: value.note.trim(),
        occurredAt: when.toISOString(),
      })
      .subscribe({
        next: (entry) => {
          this.reset();
          this.justSaved.set(true);
          this.restoreFocus();
          this.saved.emit(entry);
        },
        error: (error: unknown) => {
          this.request = undefined;
          this.saving.set(false);
          this.form.enable();
          this.failed.set(true);
          this.denied.set(isForbidden(error));
          this.restoreFocus();
        },
      });
  }

  /** A field disabled while saving drops focus to the page; put it back on the submit button. */
  private restoreFocus(): void {
    const active = this.document.activeElement;
    if (!active || active === this.document.body) {
      this.submitButton().nativeElement.focus();
    }
  }

  private reset(): void {
    this.request?.unsubscribe();
    this.request = undefined;
    this.form.enable();
    this.form.reset({ type: 'Call', occurredAt: toDateTimeLocal(new Date()), note: '' });
    this.submitted.set(false);
    this.saving.set(false);
    this.failed.set(false);
    this.denied.set(false);
    this.justSaved.set(false);
  }
}
