/**
 * Tipos de transação.
 */
export enum TransactionType {
  Expense = 0,
  Income = 1,
  Transfer = 2,
}

/**
 * Rótulos de transação.
 */
export const transactionTypeLabels = {
  [TransactionType.Expense]: 'Despesa',
  [TransactionType.Income]: 'Receita',
  [TransactionType.Transfer]: 'Transferência',
} as const;

/**
 * Payload para criação de transação.
 */
export interface CreateTransactionRequest {
  description: string;
  amount: string | number;
  type: TransactionType;
  personId: number;
}

/**
 * Resposta de transação.
 */
export interface TransactionResponse {
  id: number;
  description: string;
  amount: number;
  type: TransactionType;
  personId: number;
  personName: string;
}
