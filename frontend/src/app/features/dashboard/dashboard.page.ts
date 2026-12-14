import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { AuthService } from '../../core/auth/auth.service';

/** Placeholder: the real dashboard belongs to a later module. It only proves the guarded route and logout. */
@Component({
  selector: 'app-dashboard-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<main class="mx-auto min-h-screen w-full max-w-3xl px-4 py-8">
    <header class="flex items-center justify-between gap-3">
      <h1 class="text-2xl font-semibold text-slate-900">Dashboard</h1>
      <button type="button" (click)="logout()" [disabled]="busy()"
        class="rounded-md border border-slate-500 px-4 py-2 text-sm font-medium text-slate-800 hover:bg-slate-100 disabled:opacity-60">Log out</button>
    </header>
    <p class="mt-6 text-slate-800" data-testid="welcome">Welcome, {{ auth.user()?.fullName }}.</p>
  </main>`,
})
export class DashboardPage {
  protected readonly auth = inject(AuthService);
  protected readonly busy = signal(false);

  async logout(): Promise<void> {
    this.busy.set(true);
    await this.auth.logout();
  }
}
