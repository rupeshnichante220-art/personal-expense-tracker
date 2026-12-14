import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Inline field error. role=alert makes screen readers announce it when it appears (AUTH-FR-37). */
@Component({
  selector: 'app-field-error',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (message()) {
    <p [id]="id()" role="alert" class="mt-1 text-sm text-red-700">{{ message() }}</p>
  }`,
})
export class FieldError {
  readonly id = input.required<string>();
  readonly message = input<string | null>(null);
}
