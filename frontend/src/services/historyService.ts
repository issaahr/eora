import type {
  Account,
  Category,
  HistoryQuery,
  ManualTransactionKind,
  ManualTransactionRequest,
  MonthlyHistory,
} from '../types/history';
import { api } from './api';

export const historyService = {
  async getAccounts(signal: AbortSignal): Promise<Account[]> {
    const { data } = await api.get<Account[]>('/api/account', { signal });
    return data;
  },

  async createAccount(name: string): Promise<Account> {
    const { data } = await api.post<Account>('/api/account', { name });
    return data;
  },

  async getCategories(signal: AbortSignal): Promise<Category[]> {
    const { data } = await api.get<Category[]>('/api/category', { signal });
    return data;
  },

  async createCategory(name: string): Promise<Category> {
    const { data } = await api.post<Category>('/api/category', { name });
    return data;
  },

  async setCategory(transactionId: number, categoryId: number | null): Promise<void> {
    await api.put(`/api/transaction/${transactionId}/category`, { categoryId });
  },

  async getHistory(query: HistoryQuery, signal: AbortSignal): Promise<MonthlyHistory> {
    const { data } = await api.get<MonthlyHistory>('/api/transaction/history/paged', {
      params: {
        month: `${query.month}-01`,
        page: query.page,
        accountId: query.accountId,
        ...(query.type !== null && { type: query.type }),
        ...(query.category === 'uncategorized'
          ? { uncategorized: true }
          : query.category !== null && { categoryId: query.category }),
      },
      signal,
    });
    return data;
  },

  async createEntry(kind: ManualTransactionKind, entry: ManualTransactionRequest): Promise<void> {
    await api.post(`/api/transaction/manual-${kind}`, entry);
  },

  async updateEntry(kind: ManualTransactionKind, id: number, entry: ManualTransactionRequest): Promise<void> {
    await api.put(`/api/transaction/manual-${kind}/${id}`, entry);
  },

  async deleteEntry(kind: ManualTransactionKind, id: number): Promise<void> {
    await api.delete(`/api/transaction/manual-${kind}/${id}`);
  },
};
