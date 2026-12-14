import { ChangeDetectionStrategy, Component, ElementRef, afterNextRender, computed, inject, input, output, signal } from '@angular/core';
import { Category } from './category.models';

/**
 * Confirmation for deleting a category (CAT-FR-22, UC-04).
 *  - no expenses: plain confirmation
 *  - expenses and other categories exist: shows how many expenses move and asks for the replacement (never the category itself)
 *  - expenses and no other category: explains why deletion is blocked and offers "Create category"
 * Keyboard: focus moves into the dialog, Tab stays inside it, Escape cancels.
 */
@Component({
  selector: 'app-delete-category-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(keydown)': 'onKeydown($event)' },
  template: `
    <div class="fixed inset-0 z-10 flex items-end justify-center bg-slate-900/50 p-0 sm:items-center sm:p-4">
      <div role="dialog" aria-modal="true" aria-labelledby="delete-title" aria-describedby="delete-desc" tabindex="-1" #panel
        class="max-h-full w-full max-w-md overflow-y-auto rounded-t-lg bg-white p-5 shadow-xl sm:rounded-lg">
        <h2 id="delete-title" class="text-lg font-semibold text-slate-900">Delete "{{ category().name }}"?</h2>

        <div id="delete-desc" class="mt-3 space-y-3 text-sm text-slate-800">
          @if (category().expenseCount === 0) {
            <p>This category has no expenses. It will be deleted.</p>
          } @else if (blocked()) {
            <p data-testid="blocked">
              This category has {{ countText() }}, and you have no other category to move them to. Create another category first,
              then come back to delete this one.
            </p>
          } @else {
            <p data-testid="move-info">{{ countText() }} will be moved to another category. No expense is deleted.</p>
            <div>
              <label for="replacement" class="block font-medium">Move them to</label>
              <select id="replacement" class="mt-1 block w-full rounded-md border border-slate-400 px-3 py-2"
                [value]="replacementId()" (change)="replacementId.set($any($event.target).value)"
                [attr.aria-describedby]="error() ? 'delete-error' : null">
                <option value="">Choose a category</option>
                @for (c of options(); track c.id) {
                  <option [value]="c.id">{{ c.name }}</option>
                }
              </select>
            </div>
          }
          @if (error(); as text) {
            <p id="delete-error" role="alert" class="text-red-700" data-testid="dialog-error">{{ text }}</p>
          }
        </div>

        <div class="mt-5 flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
          <button type="button" (click)="cancelled.emit()" [disabled]="busy()"
            class="rounded-md border border-slate-500 px-4 py-2 text-sm font-medium text-slate-800 hover:bg-slate-100 disabled:opacity-60">Cancel</button>
          @if (blocked()) {
            <button type="button" (click)="createRequested.emit()"
              class="rounded-md bg-indigo-700 px-4 py-2 text-sm font-medium text-white hover:bg-indigo-800">Create category</button>
          }
          <button type="button" (click)="confirm()" [disabled]="busy() || blocked() || needsChoice()" data-testid="confirm-delete"
            class="rounded-md bg-red-700 px-4 py-2 text-sm font-medium text-white hover:bg-red-800 disabled:cursor-not-allowed disabled:opacity-50">
            {{ busy() ? 'Deleting…' : 'Delete' }}
          </button>
        </div>
      </div>
    </div>
  `,
})
export class DeleteCategoryDialog {
  readonly category = input.required<Category>();
  /** All of the user's categories; the dialog removes the one being deleted. */
  readonly all = input.required<Category[]>();
  readonly busy = input(false);
  readonly error = input<string | null>(null);

  readonly confirmed = output<string | null>();
  readonly cancelled = output<void>();
  readonly createRequested = output<void>();

  protected readonly replacementId = signal('');
  protected readonly options = computed(() => this.all().filter((c) => c.id !== this.category().id));
  protected readonly blocked = computed(() => this.category().expenseCount > 0 && this.options().length === 0);
  protected readonly needsChoice = computed(() => this.category().expenseCount > 0 && !this.replacementId());
  protected readonly countText = computed(() => {
    const n = this.category().expenseCount;
    return `${n} expense${n === 1 ? '' : 's'}`;
  });

  private readonly panel = inject<ElementRef<HTMLElement>>(ElementRef);

  constructor() {
    afterNextRender(() => this.panel.nativeElement.querySelector<HTMLElement>('[role="dialog"]')?.focus());
  }

  protected confirm(): void {
    if (this.busy() || this.blocked() || this.needsChoice()) return;
    this.confirmed.emit(this.category().expenseCount === 0 ? null : this.replacementId());
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape' && !this.busy()) {
      event.stopPropagation();
      this.cancelled.emit();
      return;
    }
    if (event.key !== 'Tab') return;
    // Keep keyboard focus inside the dialog.
    const focusable = [
      ...this.panel.nativeElement.querySelectorAll<HTMLElement>('button:not([disabled]), select:not([disabled]), [href], input:not([disabled])'),
    ];
    if (focusable.length === 0) return;
    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    const active = document.activeElement;
    if (event.shiftKey && (active === first || active?.getAttribute('role') === 'dialog')) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && active === last) {
      event.preventDefault();
      first.focus();
    }
  }
}
