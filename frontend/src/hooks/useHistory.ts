import { useEffect, useState } from 'react';

import { historyService } from '../services/historyService';
import type {
  Account,
  HistoryQuery,
  ManualExpenseRequest,
  ManualTransferRequest,
  MonthlyHistory,
} from '../types/history';

export type LoadStatus = 'loading' | 'ready' | 'error';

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
  const [query, setQuery] = useState<HistoryQuery>({ month: today.slice(0, 7), page: 1, accountId: null });
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [result, setResult] = useState<MonthlyHistory | null>(null);
  const [accountsStatus, setAccountsStatus] = useState<LoadStatus>('loading');
  const [historyStatus, setHistoryStatus] = useState<LoadStatus>('loading');
  const [accountsRevision, setAccountsRevision] = useState(0);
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

  function refreshHistory() {
    setHistoryStatus('loading');
    setHistoryRevision((revision) => revision + 1);
  }

  function changeQuery(update: Partial<HistoryQuery>) {
    setHistoryStatus('loading');
    setQuery((current) => ({ ...current, ...update }));
  }

  function showNewEntry(expense: ManualExpenseRequest, destinationAccountId?: number) {
    setHistoryStatus('loading');
    setQuery((current) => ({
      month: expense.transactionDate.slice(0, 7),
      page: 1,
      accountId:
        current.accountId === expense.accountId || current.accountId === destinationAccountId
          ? current.accountId
          : null,
    }));
  }

  async function createExpense(expense: ManualExpenseRequest) {
    await historyService.createExpense(expense);
    showNewEntry(expense);
  }

  async function updateExpense(id: number, expense: ManualExpenseRequest) {
    await historyService.updateExpense(id, expense);
    refreshHistory();
  }

  async function deleteExpense(id: number) {
    await historyService.deleteExpense(id);
    refreshHistory();
  }

  async function createTransfer(transfer: ManualTransferRequest) {
    await historyService.createTransfer(transfer);
    showNewEntry(transfer, transfer.destinationAccountId);
  }

  async function updateTransfer(id: number, transfer: ManualTransferRequest) {
    await historyService.updateTransfer(id, transfer);
    refreshHistory();
  }

  async function deleteTransfer(id: number) {
    await historyService.deleteTransfer(id);
    refreshHistory();
  }

  return {
    today,
    query,
    setMonth: (month: string) => changeQuery({ month, page: 1 }),
    setAccount: (accountId: number | null) => changeQuery({ accountId, page: 1 }),
    setPage: (page: number) => changeQuery({ page }),
    accounts,
    accountsStatus,
    result,
    historyStatus,
    createAccount,
    createExpense,
    updateExpense,
    deleteExpense,
    createTransfer,
    updateTransfer,
    deleteTransfer,
    retryAccounts: () => setAccountsRevision((revision) => revision + 1),
    retryHistory: refreshHistory,
  };
}
