import type {
  Account,
  HistoryQuery,
  ManualExpenseRequest,
  ManualTransferRequest,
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

  async createExpense(expense: ManualExpenseRequest): Promise<void> {
    await api.post('/api/transaction/manual-expense', expense);
  },

  async updateExpense(id: number, expense: ManualExpenseRequest): Promise<void> {
    await api.put(`/api/transaction/manual-expense/${id}`, expense);
  },

  async deleteExpense(id: number): Promise<void> {
    await api.delete(`/api/transaction/manual-expense/${id}`);
  },

  async createTransfer(transfer: ManualTransferRequest): Promise<void> {
    await api.post('/api/transaction/manual-transfer', transfer);
  },

  async updateTransfer(id: number, transfer: ManualTransferRequest): Promise<void> {
    await api.put(`/api/transaction/manual-transfer/${id}`, transfer);
  },

  async deleteTransfer(id: number): Promise<void> {
    await api.delete(`/api/transaction/manual-transfer/${id}`);
  },
};
