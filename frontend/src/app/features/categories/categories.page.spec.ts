import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../core/http/api-error';
import { CategoriesApi } from './categories.api';
import { CategoriesPage } from './categories.page';
import { Category } from './category.models';

const cat = (id: string, name: string, expenseCount = 0): Category => ({
  id, name, expenseCount, createdAt: '2026-12-14T00:00:00Z', updatedAt: '2026-12-14T00:00:00Z',
});

describe('CategoriesPage', () => {
  let fixture: ComponentFixture<CategoriesPage>;
  let el: HTMLElement;
  let api: { list: ReturnType<typeof vi.fn>; create: ReturnType<typeof vi.fn>; rename: ReturnType<typeof vi.fn>; delete: ReturnType<typeof vi.fn> };

  const settle = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };
  const click = async (selector: string, index = 0) => {
    el.querySelectorAll<HTMLElement>(selector)[index].click();
    await settle();
  };
  const type = async (selector: string, value: string) => {
    const input = el.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle();
  };
  const submit = async (formSelector: string) => {
    el.querySelector(formSelector)!.dispatchEvent(new Event('submit'));
    await settle();
  };
  const names = () => [...el.querySelectorAll('[data-testid="row"] p.font-medium')].map((p) => p.textContent!.trim());
  const text = () => el.textContent!.replace(/\s+/g, ' ');

  async function create(items: Category[]) {
    api = { list: vi.fn().mockResolvedValue(items), create: vi.fn(), rename: vi.fn(), delete: vi.fn() };
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: CategoriesApi, useValue: api }] });
    fixture = TestBed.createComponent(CategoriesPage);
    el = fixture.nativeElement;
    fixture.detectChanges();
    await settle();
  }

  describe('list', () => {
    it('shows each category with its expense count', async () => {
      await create([cat('1', 'Food', 3), cat('2', 'Travel', 1), cat('3', 'Bills', 0)]);
      expect(names()).toEqual(['Food', 'Travel', 'Bills']);
      expect(text()).toContain('3 expenses');
      expect(text()).toMatch(/1 expense(?!s)/);
      expect(text()).toContain('0 expenses');
    });

    it('shows the empty state when there are no categories (CAT-AC-15)', async () => {
      await create([]);
      expect(el.querySelector('[data-testid="empty"]')!.textContent).toContain('no categories yet');
      expect(el.querySelector('#new-category')).not.toBeNull(); // app stays usable
    });

    it('shows a load error with retry', async () => {
      api = { list: vi.fn().mockRejectedValueOnce(new ApiError(0, 'NETWORK', 'We could not reach the server.')).mockResolvedValue([cat('1', 'Food')]), create: vi.fn(), rename: vi.fn(), delete: vi.fn() };
      TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: CategoriesApi, useValue: api }] });
      fixture = TestBed.createComponent(CategoriesPage);
      el = fixture.nativeElement;
      fixture.detectChanges();
      await settle();
      expect(el.querySelector('[data-testid="load-error"]')!.textContent).toContain('could not reach');
      await click('[data-testid="load-error"] button');
      expect(names()).toEqual(['Food']);
    });

    it('renders markup in a name as text, never as HTML (EC-17)', async () => {
      await create([cat('1', '<img src=x onerror=alert(1)>')]);
      expect(el.querySelector('img')).toBeNull();
      expect(names()).toEqual(['<img src=x onerror=alert(1)>']);
    });
  });

  describe('add', () => {
    beforeEach(async () => create([cat('1', 'Food')]));

    it('validates on the client without calling the API', async () => {
      await submit('form[aria-label="Add a category"]');
      expect(api.create).not.toHaveBeenCalled();
      expect(el.querySelector('#add-error')!.textContent).toContain('Category name is required.');

      await type('#new-category', 'x'.repeat(51));
      await submit('form[aria-label="Add a category"]');
      expect(el.querySelector('#add-error')!.textContent).toContain('at most 50');
      expect(api.create).not.toHaveBeenCalled();
    });

    it('creates, clears the box, refreshes and announces', async () => {
      api.create.mockResolvedValue(cat('2', 'Gym'));
      api.list.mockResolvedValue([cat('1', 'Food'), cat('2', 'Gym')]);
      await type('#new-category', '  Gym  ');
      await submit('form[aria-label="Add a category"]');
      expect(api.create).toHaveBeenCalledWith('Gym');
      expect(el.querySelector<HTMLInputElement>('#new-category')!.value).toBe('');
      expect(names()).toEqual(['Food', 'Gym']);
      expect(el.querySelector('[data-testid="status"]')!.textContent).toContain('Category added.');
    });

    it('shows the duplicate error next to the field and keeps the input', async () => {
      api.create.mockRejectedValue(new ApiError(409, 'CATEGORY_NAME_EXISTS', 'You already have a category with this name.', { name: 'You already have a category with this name.' }));
      await type('#new-category', 'food');
      await submit('form[aria-label="Add a category"]');
      expect(el.querySelector('#add-error')!.textContent).toContain('You already have a category with this name.');
      expect(el.querySelector<HTMLInputElement>('#new-category')!.value).toBe('food');
      expect(el.querySelector('#new-category')!.getAttribute('aria-invalid')).toBe('true');
    });

    it('ignores a second submit while the first is running (EC-06)', async () => {
      let finish!: (c: Category) => void;
      api.create.mockReturnValue(new Promise<Category>((r) => (finish = r)));
      await type('#new-category', 'Gym');
      await submit('form[aria-label="Add a category"]');
      await submit('form[aria-label="Add a category"]');
      expect(api.create).toHaveBeenCalledTimes(1);
      expect(el.querySelector<HTMLButtonElement>('form[aria-label="Add a category"] button')!.disabled).toBe(true);
      finish(cat('2', 'Gym'));
      await settle();
    });
  });

  describe('rename', () => {
    beforeEach(async () => create([cat('1', 'Food', 2), cat('2', 'Travel')]));

    it('opens an edit box with the current name and saves', async () => {
      api.rename.mockResolvedValue(cat('1', 'Groceries', 2));
      api.list.mockResolvedValue([cat('1', 'Groceries', 2), cat('2', 'Travel')]);
      await click('button[aria-label="Rename Food"]');
      expect(el.querySelector<HTMLInputElement>('#rename-1')!.value).toBe('Food');
      await type('#rename-1', 'Groceries');
      await submit('form[aria-label="Rename Food"]');
      expect(api.rename).toHaveBeenCalledWith('1', 'Groceries');
      expect(names()[0]).toBe('Groceries');
      expect(el.querySelector('#rename-1')).toBeNull();
    });

    it('shows a duplicate error and stays in edit mode', async () => {
      api.rename.mockRejectedValue(new ApiError(409, 'CATEGORY_NAME_EXISTS', 'dup', { name: 'You already have a category with this name.' }));
      await click('button[aria-label="Rename Food"]');
      await type('#rename-1', 'Travel');
      await submit('form[aria-label="Rename Food"]');
      expect(el.querySelector('#rename-error')!.textContent).toContain('already have');
      expect(el.querySelector('#rename-1')).not.toBeNull();
    });

    it('validates on the client', async () => {
      await click('button[aria-label="Rename Food"]');
      await type('#rename-1', '   ');
      await submit('form[aria-label="Rename Food"]');
      expect(api.rename).not.toHaveBeenCalled();
      expect(el.querySelector('#rename-error')!.textContent).toContain('required');
    });

    it('cancel leaves the name unchanged', async () => {
      await click('button[aria-label="Rename Food"]');
      await type('#rename-1', 'Nope');
      await click('form[aria-label="Rename Food"] button[type="button"]');
      expect(names()).toEqual(['Food', 'Travel']);
      expect(api.rename).not.toHaveBeenCalled();
    });

    it('a category deleted elsewhere (404) closes the editor and refreshes', async () => {
      api.rename.mockRejectedValue(new ApiError(404, 'NOT_FOUND', 'Category not found.'));
      api.list.mockResolvedValue([cat('2', 'Travel')]);
      await click('button[aria-label="Rename Food"]');
      await submit('form[aria-label="Rename Food"]');
      expect(names()).toEqual(['Travel']);
      expect(el.querySelector('[data-testid="status"]')!.textContent).toContain('no longer exists');
    });
  });

  describe('delete dialog', () => {
    it('empty category: plain confirmation, no selector, sends no replacement', async () => {
      await create([cat('1', 'Food'), cat('2', 'Travel')]);
      api.delete.mockResolvedValue({ deletedCategoryId: '1', reassignedExpenseCount: 0, replacementCategoryId: null });
      api.list.mockResolvedValue([cat('2', 'Travel')]);
      await click('button[aria-label="Delete Food"]');
      expect(el.querySelector('[role="dialog"]')).not.toBeNull();
      expect(el.querySelector('select')).toBeNull();
      await click('[data-testid="confirm-delete"]');
      expect(api.delete).toHaveBeenCalledWith('1', null);
      expect(el.querySelector('[role="dialog"]')).toBeNull();
      expect(el.querySelector('[data-testid="status"]')!.textContent).toBe('Category deleted.');
      expect(names()).toEqual(['Travel']);
    });

    it('with expenses: shows the count, a selector WITHOUT the category itself, and Delete is disabled until one is chosen', async () => {
      await create([cat('1', 'Food', 3), cat('2', 'Travel'), cat('3', 'Bills')]);
      await click('button[aria-label="Delete Food"]');
      expect(el.querySelector('[data-testid="move-info"]')!.textContent).toContain('3 expenses will be moved');
      const options = [...el.querySelectorAll('select option')].map((o) => o.textContent!.trim());
      expect(options).toEqual(['Choose a category', 'Travel', 'Bills']);
      expect(el.querySelector<HTMLButtonElement>('[data-testid="confirm-delete"]')!.disabled).toBe(true);

      const select = el.querySelector<HTMLSelectElement>('#replacement')!;
      select.value = '3';
      select.dispatchEvent(new Event('change'));
      await settle();
      expect(el.querySelector<HTMLButtonElement>('[data-testid="confirm-delete"]')!.disabled).toBe(false);
    });

    it('moves expenses to the chosen category and reports how many (4.6)', async () => {
      await create([cat('1', 'Food', 3), cat('2', 'Travel'), cat('3', 'Bills')]);
      api.delete.mockResolvedValue({ deletedCategoryId: '1', reassignedExpenseCount: 3, replacementCategoryId: '3' });
      api.list.mockResolvedValue([cat('2', 'Travel'), cat('3', 'Bills', 3)]);
      await click('button[aria-label="Delete Food"]');
      const select = el.querySelector<HTMLSelectElement>('#replacement')!;
      select.value = '3';
      select.dispatchEvent(new Event('change'));
      await settle();
      await click('[data-testid="confirm-delete"]');
      expect(api.delete).toHaveBeenCalledWith('1', '3');
      expect(el.querySelector('[data-testid="status"]')!.textContent).toBe('Category deleted. 3 expenses moved to Bills.');
    });

    it('blocked when it has expenses and there is no other category (4.7)', async () => {
      await create([cat('1', 'Food', 2)]);
      await click('button[aria-label="Delete Food"]');
      expect(el.querySelector('[data-testid="blocked"]')!.textContent).toContain('Create another category first');
      expect(el.querySelector('select')).toBeNull();
      expect(el.querySelector<HTMLButtonElement>('[data-testid="confirm-delete"]')!.disabled).toBe(true);
      expect(api.delete).not.toHaveBeenCalled();
    });

    it('"Create category" closes the dialog and focuses the add box', async () => {
      await create([cat('1', 'Food', 2)]);
      document.body.appendChild(el);
      await click('button[aria-label="Delete Food"]');
      const create_ = [...el.querySelectorAll<HTMLButtonElement>('[role="dialog"] button')].find((b) => b.textContent!.includes('Create category'))!;
      create_.click();
      await settle();
      await Promise.resolve();
      expect(el.querySelector('[role="dialog"]')).toBeNull();
      expect(document.activeElement).toBe(el.querySelector('#new-category'));
      el.remove();
    });

    it('Escape and Cancel close without deleting', async () => {
      await create([cat('1', 'Food'), cat('2', 'Travel')]);
      await click('button[aria-label="Delete Food"]');
      el.querySelector('app-delete-category-dialog')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await settle();
      expect(el.querySelector('[role="dialog"]')).toBeNull();
      await click('button[aria-label="Delete Food"]');
      await click('[role="dialog"] button'); // Cancel is the first button
      expect(el.querySelector('[role="dialog"]')).toBeNull();
      expect(api.delete).not.toHaveBeenCalled();
    });

    it('the dialog is labelled and modal for assistive technology', async () => {
      await create([cat('1', 'Food')]);
      await click('button[aria-label="Delete Food"]');
      const dialog = el.querySelector('[role="dialog"]')!;
      expect(dialog.getAttribute('aria-modal')).toBe('true');
      expect(el.querySelector('#' + dialog.getAttribute('aria-labelledby'))!.textContent).toContain('Delete "Food"');
    });

    it('server says a replacement is now required (409): refreshes, keeps the dialog and explains (EC-10)', async () => {
      await create([cat('1', 'Food', 0), cat('2', 'Travel')]);
      api.delete.mockRejectedValue(new ApiError(409, 'REPLACEMENT_REQUIRED', 'Choose a category to move the expenses to.'));
      api.list.mockResolvedValue([cat('1', 'Food', 4), cat('2', 'Travel')]);
      await click('button[aria-label="Delete Food"]');
      await click('[data-testid="confirm-delete"]');
      expect(el.querySelector('[data-testid="dialog-error"]')!.textContent).toContain('Choose a category to move the expenses to.');
      expect(el.querySelector('[data-testid="move-info"]')!.textContent).toContain('4 expenses');
      expect(el.querySelector('select')).not.toBeNull();
    });

    it('a 404 on delete (retry after success) is treated as already deleted (EC-07)', async () => {
      await create([cat('1', 'Food'), cat('2', 'Travel')]);
      api.delete.mockRejectedValue(new ApiError(404, 'NOT_FOUND', 'Category not found.'));
      api.list.mockResolvedValue([cat('2', 'Travel')]);
      await click('button[aria-label="Delete Food"]');
      await click('[data-testid="confirm-delete"]');
      expect(el.querySelector('[role="dialog"]')).toBeNull();
      expect(names()).toEqual(['Travel']);
      expect(el.querySelector('[data-testid="status"]')!.textContent).toContain('already deleted');
    });

    it('a network failure keeps the dialog open with a message and does not change the list', async () => {
      await create([cat('1', 'Food'), cat('2', 'Travel')]);
      api.delete.mockRejectedValue(new ApiError(0, 'NETWORK', 'We could not reach the server. Check your connection and try again.'));
      await click('button[aria-label="Delete Food"]');
      await click('[data-testid="confirm-delete"]');
      expect(el.querySelector('[data-testid="dialog-error"]')!.textContent).toContain('could not reach');
      expect(names()).toEqual(['Food', 'Travel']);
      expect(el.querySelector<HTMLButtonElement>('[data-testid="confirm-delete"]')!.disabled).toBe(false);
    });
  });
});
