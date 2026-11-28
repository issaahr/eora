import type {
  Account,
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

  async getHistory(query: HistoryQuery, signal: AbortSignal): Promise<MonthlyHistory> {
    const { data } = await api.get<MonthlyHistory>('/api/transaction/history/paged', {
      params: { ...query, month: `${query.month}-01` },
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
