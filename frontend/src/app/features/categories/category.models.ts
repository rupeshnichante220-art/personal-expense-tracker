export interface Category {
  id: string;
  name: string;
  expenseCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface CategoryList {
  items: Category[];
}

export interface DeleteCategoryResult {
  deletedCategoryId: string;
  reassignedExpenseCount: number;
  replacementCategoryId?: string | null;
}
