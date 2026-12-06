import { Component, computed, inject } from '@angular/core';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { CurrentUserStore } from '../current-user';

/** "Maya Chen" → "MC"; a single word gives one letter. */
export function initialsOf(name: string): string {
  const words = name.trim().split(/\s+/).filter(Boolean);
  if (words.length === 0) return '';
  const first = words[0].charAt(0);
  const last = words.length > 1 ? words[words.length - 1].charAt(0) : '';
  return (first + last).toUpperCase();
}

@Component({
  selector: 'app-user-chip',
  templateUrl: './user-chip.html',
  host: { class: 'flex items-center gap-3' },
})
export class UserChip {
  private readonly oidc = inject(OidcSecurityService);
  protected readonly me = inject(CurrentUserStore).me;
  protected readonly initials = computed(() =>
    this.me.hasValue() ? initialsOf(this.me.value().displayName) : '',
  );

  protected signOut(): void {
    this.oidc.logoff().subscribe();
  }
}
