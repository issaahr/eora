import { useEffect, useState } from 'react';

import { historyService } from '../services/historyService';
import type {
  Account,
  Category,
  CategoryFilter,
  HistoryQuery,
  ManualTransactionKind,
  ManualTransactionRequest,
  ManualTransferRequest,
  MonthlyHistory,
} from '../types/history';
import { TransactionType } from '../types/transaction';

export type LoadStatus = 'loading' | 'ready' | 'error';

const transactionTypeByKind = {
  expense: TransactionType.Expense,
  income: TransactionType.Income,
  transfer: TransactionType.Transfer,
} satisfies Record<ManualTransactionKind, TransactionType>;

function todayInFortaleza() {
  const parts = new Intl.DateTimeFormat('pt-BR', {
    timeZone: 'America/Fortaleza',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts();
  const year = parts.find(({ type }) => type === 'year')?.value;
  const month = parts.find(({ type }) => type === 'month')?.value;
  const day = parts.find(({ type }) => type === 'day')?.value;

  return `${year}-${month}-${day}`;
}

export function useHistory() {
  const [today] = useState(todayInFortaleza);
  const [query, setQuery] = useState<HistoryQuery>({
    month: today.slice(0, 7),
    page: 1,
    accountId: null,
    type: null,
    category: null,
  });
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [categories, setCategories] = useState<Category[]>([]);
  const [result, setResult] = useState<MonthlyHistory | null>(null);
  const [accountsStatus, setAccountsStatus] = useState<LoadStatus>('loading');
  const [categoriesStatus, setCategoriesStatus] = useState<LoadStatus>('loading');
  const [historyStatus, setHistoryStatus] = useState<LoadStatus>('loading');
  const [accountsRevision, setAccountsRevision] = useState(0);
  const [categoriesRevision, setCategoriesRevision] = useState(0);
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

    return () => controller.abort();
  }, [query, historyRevision]);

  async function createAccount(name: string) {
    const account = await historyService.createAccount(name);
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
      month: entry.transactionDate.slice(0, 7),
      page: 1,
      accountId:
        current.accountId === entry.accountId || current.accountId === destinationAccountId ? current.accountId : null,
      type: current.type === transactionTypeByKind[kind] ? current.type : null,
      category: current.category === 'uncategorized' ? current.category : null,
    }));
  }

  async function createEntry(kind: ManualTransactionKind, entry: ManualTransactionRequest | ManualTransferRequest) {
    await historyService.createEntry(kind, entry);
    showNewEntry(kind, entry);
  }

  async function updateEntry(kind: ManualTransactionKind, id: number, entry: ManualTransactionRequest) {
    await historyService.updateEntry(kind, id, entry);
    refreshHistory();
  }

  async function deleteEntry(kind: ManualTransactionKind, id: number) {
    await historyService.deleteEntry(kind, id);
    refreshHistory();
  }

  async function setTransactionCategory(id: number, categoryId: number | null) {
    await historyService.setCategory(id, categoryId);
    refreshHistory();
  }

  return {
    today,
    query,
    setMonth: (month: string) => changeQuery({ month, page: 1 }),
    setAccount: (accountId: number | null) => changeQuery({ accountId, page: 1 }),
    setType: (type: TransactionType | null) => changeQuery({ type, page: 1 }),
    setCategoryFilter: (category: CategoryFilter) => changeQuery({ category, page: 1 }),
    setPage: (page: number) => changeQuery({ page }),
    accounts,
    accountsStatus,
    categories,
    categoriesStatus,
    result,
    historyStatus,
    createAccount,
    createCategory,
    setTransactionCategory,
    createEntry,
    updateEntry,
    deleteEntry,
    retryAccounts: () => setAccountsRevision((revision) => revision + 1),
    retryCategories: () => setCategoriesRevision((revision) => revision + 1),
    retryHistory: refreshHistory,
  };
}
