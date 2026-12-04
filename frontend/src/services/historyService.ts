import type {
  Account,
  AccountKind,
  AccountTransaction,
  Category,
  HistoryQuery,
  ManualTransactionKind,
  ManualTransactionRequest,
  MonthlyHistory,
} from '../types/history';
import type { ReviewCardMonthRequest } from '../types/imports';
import { api } from './api';

function versionHeader(version: number) {
  return { headers: { 'X-Transaction-Version': version } };
}

export const historyService = {
  async getAccounts(signal: AbortSignal): Promise<Account[]> {
    const { data } = await api.get<Account[]>('/api/account', { signal });
    return data;
  },

  async createAccount(name: string, kind: AccountKind): Promise<Account> {
    const { data } = await api.post<Account>('/api/account', {
      name,
      ...(kind !== 'Unclassified' && { kind }),
    });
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

  async setCategory(transactionId: number, categoryId: number | null, version: number): Promise<void> {
    await api.put(`/api/transaction/${transactionId}/category`, { categoryId }, versionHeader(version));
  },

  async reviewBillingMonth(id: number, request: ReviewCardMonthRequest): Promise<void> {
    await api.post(`/api/transaction/${id}/billing-month`, request);
  },

  async getHistory(query: HistoryQuery, signal: AbortSignal): Promise<MonthlyHistory> {
    const { data } = await api.get<MonthlyHistory>('/api/transaction/history/paged', {
      params: {
        month: `${query.month}-01`,
        page: query.page,
        ...(query.stricken && { stricken: true }),
        accountId: query.accountId,
        ...(query.pendingCategoryReview
          ? { pendingCategoryReview: true }
          : {
              ...(query.type !== null && { type: query.type }),
              ...(query.category === 'uncategorized'
                ? { uncategorized: true }
                : query.category !== null && { categoryId: query.category }),
            }),
      },
      signal,
    });
    return data;
  },

  async createEntry(
    kind: ManualTransactionKind,
    entry: ManualTransactionRequest,
    idempotencyKey: string,
  ): Promise<void> {
    await api.post(`/api/transaction/manual-${kind}`, entry, { headers: { 'Idempotency-Key': idempotencyKey } });
  },

  async updateEntry(
    kind: ManualTransactionKind,
    id: number,
    entry: ManualTransactionRequest,
    version: number,
  ): Promise<void> {
    await api.put(`/api/transaction/manual-${kind}/${id}`, entry, versionHeader(version));
  },

  async editImported(transaction: AccountTransaction, entry: ManualTransactionRequest) {
    const { description, amount, transactionDate } = entry;
    await api.put(
      `/api/transaction/${transaction.id}/imported`,
      { description, amount, transactionDate },
      versionHeader(transaction.version),
    );
  },

  async setStricken(transactionId: number, isStricken: boolean, version: number) {
    await api.put(`/api/transaction/${transactionId}/stricken`, { isStricken }, versionHeader(version));
  },

  async deleteEntry(kind: ManualTransactionKind, id: number, version: number): Promise<void> {
    await api.delete(`/api/transaction/manual-${kind}/${id}`, versionHeader(version));
  },
};
