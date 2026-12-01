export interface CategoryLimitUsage {
  categoryId: number;
  categoryName: string;
  amountDecimal: string;
  spentDecimal: string;
  remainingDecimal: string;
  exceededDecimal: string;
  version: string;
}

export interface MonthlyCategoryLimitUsage {
  month: string;
  items: CategoryLimitUsage[];
}

export interface UpdateCategoryLimitRequest {
  amount: string;
}

export interface CreateCategoryLimitRequest extends UpdateCategoryLimitRequest {
  categoryId: number;
}
