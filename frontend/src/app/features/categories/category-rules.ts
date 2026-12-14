/** Client copy of the category name rules (category-management.md section 6). The server is the authority and decides uniqueness. */
export const MAX_CATEGORY_NAME = 50;

const hasControl = (s: string) => /[\p{Cc}\u2028\u2029]/u.test(s);

export function validateCategoryName(value: string): string | null {
  const v = value.trim();
  if (!v) return 'Category name is required.';
  if (Array.from(v).length > MAX_CATEGORY_NAME) return 'Category name must be at most 50 characters.';
  if (hasControl(v)) return 'Category name contains invalid characters.';
  return null;
}
