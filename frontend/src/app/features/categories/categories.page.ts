import { ChangeDetectionStrategy, Component, ElementRef, OnInit, inject, signal, viewChild } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiError } from '../../core/http/api-error';
import { FieldError } from '../../shared/ui/field-error';
import { CategoriesApi } from './categories.api';
import { validateCategoryName } from './category-rules';
import { Category } from './category.models';
import { DeleteCategoryDialog } from './delete-category-dialog';

@Component({
  selector: 'app-categories-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, FieldError, DeleteCategoryDialog],
  templateUrl: './categories.page.html',
})
export class CategoriesPage implements OnInit {
  private readonly api = inject(CategoriesApi);

  readonly items = signal<Category[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  /** Polite announcement of the last success ("Category added.") for screen readers. */
  readonly status = signal<string | null>(null);

  // --- add
  readonly addName = new FormControl('', { nonNullable: true });
  readonly adding = signal(false);
  readonly addError = signal<string | null>(null);
  private readonly addInput = viewChild<ElementRef<HTMLInputElement>>('addInput');

  // --- rename
  readonly editingId = signal<string | null>(null);
  readonly renameName = new FormControl('', { nonNullable: true });
  readonly renaming = signal(false);
  readonly renameError = signal<string | null>(null);

  // --- delete
  readonly deleting = signal<Category | null>(null);
  readonly deleteBusy = signal(false);
  readonly deleteError = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.loadError.set(null);
    try {
      this.items.set(await this.api.list());
    } catch (e) {
      this.loadError.set((e as ApiError).message);
    } finally {
      this.loading.set(false);
    }
  }

  // ---------- add ----------
  async add(): Promise<void> {
    if (this.adding()) return; // no double submit (EC-06)
    const problem = validateCategoryName(this.addName.value);
    if (problem) {
      this.addError.set(problem);
      return;
    }
    this.adding.set(true);
    this.addError.set(null);
    try {
      await this.api.create(this.addName.value.trim());
      this.addName.reset('');
      this.status.set('Category added.');
      await this.refreshQuietly();
    } catch (e) {
      const err = e as ApiError;
      this.addError.set(err.fields['name'] ?? err.message); // input is kept
    } finally {
      this.adding.set(false);
    }
  }

  focusAdd(): void {
    this.addInput()?.nativeElement.focus();
  }

  // ---------- rename ----------
  startRename(c: Category): void {
    this.editingId.set(c.id);
    this.renameName.setValue(c.name);
    this.renameError.set(null);
  }

  cancelRename(): void {
    this.editingId.set(null);
    this.renameError.set(null);
  }

  async saveRename(c: Category): Promise<void> {
    if (this.renaming()) return;
    const problem = validateCategoryName(this.renameName.value);
    if (problem) {
      this.renameError.set(problem);
      return;
    }
    this.renaming.set(true);
    this.renameError.set(null);
    try {
      await this.api.rename(c.id, this.renameName.value.trim());
      this.editingId.set(null);
      this.status.set('Category renamed.');
      await this.refreshQuietly();
    } catch (e) {
      const err = e as ApiError;
      if (err.status === 404) {
        // Deleted elsewhere in the meantime: show the truth rather than a dead edit box.
        this.editingId.set(null);
        this.status.set('That category no longer exists.');
        await this.refreshQuietly();
      } else {
        this.renameError.set(err.fields['name'] ?? err.message);
      }
    } finally {
      this.renaming.set(false);
    }
  }

  // ---------- delete ----------
  openDelete(c: Category): void {
    this.deleteError.set(null);
    this.deleting.set(c);
  }

  closeDelete(): void {
    this.deleting.set(null);
    this.deleteError.set(null);
  }

  createFromDialog(): void {
    this.closeDelete();
    queueMicrotask(() => this.focusAdd());
  }

  async confirmDelete(replacementId: string | null): Promise<void> {
    const target = this.deleting();
    if (!target || this.deleteBusy()) return;
    this.deleteBusy.set(true);
    this.deleteError.set(null);
    try {
      const result = await this.api.delete(target.id, replacementId);
      const replacement = this.items().find((c) => c.id === result.replacementCategoryId);
      this.closeDelete();
      this.status.set(
        result.reassignedExpenseCount > 0
          ? `Category deleted. ${result.reassignedExpenseCount} expense${result.reassignedExpenseCount === 1 ? '' : 's'} moved to ${replacement?.name ?? 'the chosen category'}.`
          : 'Category deleted.',
      );
      await this.refreshQuietly();
    } catch (e) {
      await this.handleDeleteFailure(e as ApiError);
    } finally {
      this.deleteBusy.set(false);
    }
  }

  private async handleDeleteFailure(err: ApiError): Promise<void> {
    if (err.status === 404) {
      // A retried delete whose first attempt succeeded (EC-07): treat as already deleted.
      this.closeDelete();
      this.status.set('That category was already deleted.');
      await this.refreshQuietly();
      return;
    }
    // Expense counts or categories changed since the dialog opened (EC-10): show the real state and explain.
    await this.refreshQuietly();
    const fresh = this.items().find((c) => c.id === this.deleting()?.id);
    if (fresh) this.deleting.set(fresh);
    this.deleteError.set(err.message);
  }

  /** Reload the list after a change without flashing the loading state; a failure here is shown but does not undo the change. */
  private async refreshQuietly(): Promise<void> {
    try {
      this.items.set(await this.api.list());
      this.loadError.set(null);
    } catch (e) {
      this.loadError.set((e as ApiError).message);
    }
  }
}
