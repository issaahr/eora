import { useCallback, useEffect, useRef, useState } from 'react';

import { readApiFailure } from '../services/apiFailure';
import { historyService } from '../services/historyService';
import type {
  Account,
  AccountKind,
  AccountTransaction,
  Category,
  CategoryFilter,
  HistoryQuery,
  ManualTransactionKind,
  ManualTransactionRequest,
  ManualTransferRequest,
  MonthlyHistory,
} from '../types/history';
import { TransactionType } from '../types/transaction';
import { todayInFortaleza } from '../utils/calendar';
import type { HistoryLinkFilters } from '../utils/historyLinks';

export type LoadStatus = 'loading' | 'ready' | 'error';

const transactionTypeByKind = {
  expense: TransactionType.Expense,
  income: TransactionType.Income,
  transfer: TransactionType.Transfer,
} satisfies Record<ManualTransactionKind, TransactionType>;

export function useHistory(initialFilters: HistoryLinkFilters = {}) {
  const [today] = useState(todayInFortaleza);
  const [query, setQuery] = useState<HistoryQuery>({
    month: initialFilters.month ?? today.slice(0, 7),
    page: 1,
    accountId: null,
    type: initialFilters.type ?? null,
    category: initialFilters.category ?? null,
    pendingCategoryReview: false,
  });
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [categories, setCategories] = useState<Category[]>([]);
  const [result, setResult] = useState<MonthlyHistory | null>(null);
  const [accountsStatus, setAccountsStatus] = useState<LoadStatus>('loading');
  const [categoriesStatus, setCategoriesStatus] = useState<LoadStatus>('loading');
  const [historyStatus, setHistoryStatus] = useState<LoadStatus>('loading');
  const [accountsRevision, setAccountsRevision] = useState(0);
  const [categoriesRevision, setCategoriesRevision] = useState(0);
  const [moreStatus, setMoreStatus] = useState<LoadStatus>('ready');
  const nextRequest = useRef<AbortController | null>(null);
  const [historyRevision, setHistoryRevision] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setAccountsStatus('loading');
    void historyService
      .getAccounts(controller.signal)
      .then((data) => {
        if (controller.signal.aborted) return;
        setAccounts(data);
        setAccountsStatus('ready');
      })
      .catch(() => {
        if (!controller.signal.aborted) setAccountsStatus('error');
      });

    return () => controller.abort();
  }, [accountsRevision]);

  useEffect(() => {
    const controller = new AbortController();
    setCategoriesStatus('loading');
    void historyService
      .getCategories(controller.signal)
      .then((data) => {
        if (controller.signal.aborted) return;
        setCategories(data);
        setCategoriesStatus('ready');
      })
      .catch(() => {
        if (!controller.signal.aborted) setCategoriesStatus('error');
      });

    return () => controller.abort();
  }, [categoriesRevision]);

  useEffect(() => {
    const controller = new AbortController();
    setHistoryStatus('loading');
    setMoreStatus('ready');
    void historyService
      .getHistory(query, controller.signal)
      .then((data) => {
        if (controller.signal.aborted) return;
        setResult(data);
        setHistoryStatus('ready');
      })
      .catch(() => {
        if (!controller.signal.aborted) setHistoryStatus('error');
      });

    return () => {
      controller.abort();
      nextRequest.current?.abort();
      nextRequest.current = null;
    };
  }, [query, historyRevision]);

  const hasMore = result !== null && result.page * result.pageSize < result.totalCount;
  const loadMore = useCallback(async () => {
    if (!result || !hasMore || historyStatus !== 'ready' || nextRequest.current) return;
    const controller = new AbortController();
    nextRequest.current = controller;
    setMoreStatus('loading');
    try {
      const data = await historyService.getHistory({ ...query, page: result.page + 1 }, controller.signal);
      if (controller.signal.aborted) return;
      const seen = new Set(result.items.map((item) => item.id));
      setResult({ ...data, items: [...result.items, ...data.items.filter((item) => !seen.has(item.id))] });
      setMoreStatus('ready');
    } catch {
      if (!controller.signal.aborted) setMoreStatus('error');
    } finally {
      if (nextRequest.current === controller) nextRequest.current = null;
    }
  }, [hasMore, historyStatus, query, result]);

  async function createAccount(name: string, kind: AccountKind) {
    const account = await historyService.createAccount(name, kind);
    setAccounts((current) => [...current, account]);
    return account;
  }

  async function createCategory(name: string) {
    const category = await historyService.createCategory(name);
    setCategories((current) =>
      [...current, category].sort((first, second) => first.name.localeCompare(second.name, 'pt-BR')),
    );
  }

  function refreshHistory() {
    setHistoryStatus('loading');
    setHistoryRevision((revision) => revision + 1);
  }

  function changeQuery(update: Partial<HistoryQuery>) {
    setHistoryStatus('loading');
    setQuery((current) => ({ ...current, ...update }));
  }

  function showNewEntry(kind: ManualTransactionKind, entry: ManualTransactionRequest | ManualTransferRequest) {
    const destinationAccountId = 'destinationAccountId' in entry ? entry.destinationAccountId : null;
    setHistoryStatus('loading');
    setQuery((current) => ({
      ...current,
      stricken: false,
      month: (entry.billingDueDate ?? entry.transactionDate).slice(0, 7),
      page: 1,
      accountId:
        current.accountId === entry.accountId || current.accountId === destinationAccountId ? current.accountId : null,
      type: current.type === transactionTypeByKind[kind] ? current.type : null,
      category: current.category === 'uncategorized' ? current.category : null,
    }));
  }

  async function createEntry(
    kind: ManualTransactionKind,
    entry: ManualTransactionRequest | ManualTransferRequest,
    idempotencyKey: string,
  ) {
    await historyService.createEntry(kind, entry, idempotencyKey);
    showNewEntry(kind, entry);
  }

  async function updateEntry(
    kind: ManualTransactionKind,
    transaction: AccountTransaction,
    entry: ManualTransactionRequest,
  ) {
    if (transaction.isImported) await historyService.editImported(transaction, entry);
    else await historyService.updateEntry(kind, transaction.id, entry, transaction.version);
    refreshHistory();
  }

  async function deleteEntry(kind: ManualTransactionKind, transaction: AccountTransaction) {
    await historyService.deleteEntry(kind, transaction.id, transaction.version);
    refreshHistory();
  }

  async function setTransactionCategory(transaction: AccountTransaction, categoryId: number | null) {
    await historyService.setCategory(transaction.id, categoryId, transaction.version);
    refreshHistory();
  }

  async function reviewBillingMonth(transaction: AccountTransaction, month: string) {
    await historyService.reviewBillingMonth(transaction.id, { month, version: transaction.version });
    setQuery((current) => ({ ...current, month: month.slice(0, 7), page: 1 }));
    refreshHistory();
  }

  return {
    today,
    query,
    setMonth: (month: string) => changeQuery({ month, page: 1 }),
    setAccount: (accountId: number | null) => changeQuery({ accountId, page: 1 }),
    setType: (type: TransactionType | null) => changeQuery({ type, page: 1 }),
    setCategoryFilter: (category: CategoryFilter) => changeQuery({ category, page: 1 }),
    setStrickenFilter: (stricken: boolean) => changeQuery({ stricken, pendingCategoryReview: false, page: 1 }),
    setPendingCategoryReview: (pendingCategoryReview: boolean) =>
      changeQuery({ pendingCategoryReview, stricken: false, page: 1 }),
    hasMore,
    moreStatus,
    loadMore,
    accounts,
    accountsStatus,
    categories,
    categoriesStatus,
    result,
    historyStatus,
    getConflict(error: unknown) {
      const failure = readApiFailure(error);
      if (failure.status !== 409) return undefined;
      refreshHistory();
      return failure;
    },
    createAccount,
    createCategory,
    setTransactionCategory,
    reviewBillingMonth,
    createEntry,
    updateEntry,
    deleteEntry,
    async setStricken(entry: AccountTransaction) {
      await historyService.setStricken(entry.id, !entry.isStricken, entry.version);
      refreshHistory();
    },
    retryAccounts: () => setAccountsRevision((revision) => revision + 1),
    retryCategories: () => setCategoriesRevision((revision) => revision + 1),
    retryHistory: refreshHistory,
  };
}
