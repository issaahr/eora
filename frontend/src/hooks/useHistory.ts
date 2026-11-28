import { useEffect, useState } from 'react';

import type { ManualExpense } from '../schemas/manualEntrySchema';
import { historyService } from '../services/historyService';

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
  const [month, setMonth] = useState(today.slice(0, 7));
  const [accounts, setAccounts] = useState<Awaited<ReturnType<typeof historyService.getAccounts>>>([]);
  const [transactions, setTransactions] = useState<Awaited<ReturnType<typeof historyService.getHistory>>>([]);
  const [accountsStatus, setAccountsStatus] = useState<'loading' | 'ready' | 'error'>('loading');
  const [historyStatus, setHistoryStatus] = useState<'loading' | 'ready' | 'error'>('loading');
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
      .getHistory(month, controller.signal)
      .then((data) => {
        if (controller.signal.aborted) return;
        setTransactions(data);
        setHistoryStatus('ready');
      })
      .catch(() => {
        if (!controller.signal.aborted) setHistoryStatus('error');
      });

    return () => controller.abort();
  }, [month, historyRevision]);

  async function createAccount(name: string) {
    const account = await historyService.createAccount(name);
    setAccounts((current) => [...current, account]);
    return account;
  }

  function refreshHistory() {
    setHistoryStatus('loading');
    setHistoryRevision((revision) => revision + 1);
  }

  async function createExpense(expense: ManualExpense) {
    await historyService.createExpense(expense);
    setMonth(expense.transactionDate.slice(0, 7));
    refreshHistory();
  }

  async function updateExpense(id: number, expense: ManualExpense) {
    await historyService.updateExpense(id, expense);
    refreshHistory();
  }

  async function deleteExpense(id: number) {
    await historyService.deleteExpense(id);
    refreshHistory();
  }

  return {
    today,
    month,
    setMonth,
    accounts,
    accountsStatus,
    transactions,
    historyStatus,
    createAccount,
    createExpense,
    updateExpense,
    deleteExpense,
    retryAccounts: () => setAccountsRevision((revision) => revision + 1),
    retryHistory: refreshHistory,
  };
}
