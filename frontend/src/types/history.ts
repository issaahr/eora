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
}
