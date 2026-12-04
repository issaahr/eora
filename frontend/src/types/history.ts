import { TransactionType } from './transaction';

export interface Account {
  id: number;
  name: string;
  kind?: AccountKind;
}

export type AccountKind = 'Unclassified' | 'BankAccount' | 'CreditCard';

export interface Category {
  id: number;
  name: string;
}

export type CategoryFilter = number | 'uncategorized' | null;

export const uncategorizedLabel = 'Sem categoria';

export function categoryLabel(name: string) {
  return 'Categoria · ' + name;
}

export type ManualTransactionKind = 'expense' | 'income' | 'transfer';

export const manualKindByType: Record<TransactionType, ManualTransactionKind> = {
  [TransactionType.Expense]: 'expense',
  [TransactionType.Income]: 'income',
  [TransactionType.Transfer]: 'transfer',
};

export const manualTransactionLabels: Record<ManualTransactionKind, string> = {
  expense: 'despesa',
  income: 'receita',
  transfer: 'transferência',
};

export interface ManualTransactionRequest {
  accountId: number;
  description: string;
  amount: string;
  transactionDate: string;
  billingDueDate?: string;
  clearBillingDueDate?: boolean;
}

export interface ManualTransferRequest extends ManualTransactionRequest {
  destinationAccountId: number;
}

export interface HistoryQuery {
  month: string;
  page: number;
  accountId: number | null;
  type: TransactionType | null;
  category: CategoryFilter;
  pendingCategoryReview: boolean;
  stricken?: boolean;
}

export interface MonthlyHistory {
  items: AccountTransaction[];
  page: number;
  pageSize: number;
  totalCount: number;
  incomeDecimal: string;
  expenseDecimal: string;
  netMovementDecimal: string;
}

export interface AccountTransaction {
  id: number;
  version: number;
  accountId: number;
  accountName: string;
  description: string;
  amount: number;
  amountDecimal: string;
  type: TransactionType;
  transactionDate: string;
  isManualExpense: boolean;
  isStricken?: boolean;
  isImported?: boolean;
  isBankLinked?: boolean;
  billingDueDate?: string;
  isBillingPending?: boolean;
  billingForecastMonth?: string;
  reviewedBillingMonth?: string;
  canReviewBillingMonth?: boolean;
  billingForecastEvidence?: BillingForecastEvidence;
  isManualIncome: boolean;
  categoryId: number | null;
  categoryName: string | null;
  categoryManuallySet: boolean;
  destinationAccountId?: number | null;
  destinationAccountName?: string | null;
  isManualTransfer?: boolean;
}
import type { BillingForecastEvidence } from './imports';
