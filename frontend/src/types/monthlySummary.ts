export interface MonthlyCategorySpending {
  categoryId: number;
  categoryName: string;
  expenseDecimal: string;
}

export interface MonthlyCategoryChange {
  categoryId: number;
  categoryName: string;
  currentExpenseDecimal: string;
  previousExpenseDecimal: string;
  changeDecimal: string;
}

export interface MonthlySummary {
  month: string;
  incomeDecimal: string;
  expenseDecimal: string;
  netMovementDecimal: string;
  uncategorizedExpenseDecimal: string;
  categories: MonthlyCategorySpending[];
  comparison: {
    previousMonth: string;
    categoryChanges: MonthlyCategoryChange[];
    largestIncreases: MonthlyCategoryChange[];
  } | null;
}
