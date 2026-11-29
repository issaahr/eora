import type { CreateTransactionRequest, TransactionResponse } from '../types/transaction';
import { api } from './api';

const legacyPageSize = 100;

async function listTransactions(url: string): Promise<TransactionResponse[]> {
  const transactions: TransactionResponse[] = [];
  for (let page = 1; ; page += 1) {
    const { data } = await api.get<TransactionResponse[]>(url, { params: { page, pageSize: legacyPageSize } });
    transactions.push(...data);
    if (data.length < legacyPageSize) return transactions;
  }
}

/**
 * Serviço responsável pelas operações relacionadas às transações.
 */
export const transactionService = {
  /**
   * Lista todas as transações cadastradas.
   */
  getAll(): Promise<TransactionResponse[]> {
    return listTransactions('/api/Transaction');
  },

  /**
   * Lista as transações vinculadas a uma pessoa.
   */
  getByPerson(personId: number): Promise<TransactionResponse[]> {
    return listTransactions(`/api/Transaction/person/${personId}`);
  },

  /**
   * Cria uma nova transação.
   */
  async create(request: CreateTransactionRequest): Promise<TransactionResponse> {
    const response = await api.post<TransactionResponse>('/api/Transaction', request);

    return response.data;
  },
};
