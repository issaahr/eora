import type { TransactionType } from './transaction';

export interface Account {
  id: number;
  name: string;
}

export interface ManualExpenseRequest {
  accountId: number;
  description: string;
  amount: string;
  transactionDate: string;
}

export interface ManualTransferRequest extends ManualExpenseRequest {
  destinationAccountId: number;
}

export interface HistoryQuery {
  month: string;
  page: number;
  accountId: number | null;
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
  accountId: number;
  accountName: string;
  description: string;
  amount: number;
  amountDecimal: string;
  type: TransactionType;
  transactionDate: string;
  isManualExpense: boolean;
  destinationAccountId?: number | null;
  destinationAccountName?: string | null;
  isManualTransfer?: boolean;
}
