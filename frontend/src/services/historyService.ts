import type { CreateManualExpense } from '../schemas/manualEntrySchema';
import { api } from './api';

interface Account {
  id: number;
  name: string;
}

interface AccountTransaction extends CreateManualExpense {
  id: number;
  accountName: string;
}

export const historyService = {
  async getAccounts(signal: AbortSignal): Promise<Account[]> {
    const { data } = await api.get<Account[]>('/api/account', { signal });
    return data;
  },

  async createAccount(name: string): Promise<Account> {
    const { data } = await api.post<Account>('/api/account', { name });
    return data;
  },

  async getHistory(month: string, signal: AbortSignal): Promise<AccountTransaction[]> {
    const { data } = await api.get<AccountTransaction[]>('/api/transaction/history', {
      params: { month: `${month}-01` },
      signal,
    });
    return data;
  },

  async createExpense(expense: CreateManualExpense): Promise<void> {
    await api.post('/api/transaction/manual-expense', expense);
  },
};
