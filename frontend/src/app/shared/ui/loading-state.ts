import { ChangeDetectionStrategy, Component } from '@angular/core';

@Component({
  selector: 'app-loading-state',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<div class="flex min-h-screen items-center justify-center" role="status" aria-live="polite">
    <span class="mr-3 h-5 w-5 animate-spin rounded-full border-2 border-slate-300 border-t-indigo-600" aria-hidden="true"></span>
    <span class="text-slate-600">Loading…</span>
  </div>`,
})
export class LoadingState {}
