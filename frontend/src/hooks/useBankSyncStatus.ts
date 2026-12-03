import { useEffect, useState } from 'react';

import { importService } from '../services/importService';
import type { BankSyncStatus } from '../types/imports';

type Result = { status: 'loading' | 'error' } | { status: 'ready'; data: BankSyncStatus[] };
const pendingRefreshMs = 5000;

export function useBankSyncStatus() {
  const [result, setResult] = useState<Result>({ status: 'loading' });
  const [revision, setRevision] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    void importService.getBankSyncStatus(controller.signal).then(
      (data) => {
        if (!controller.signal.aborted) setResult({ status: 'ready', data });
      },
      () => {
        if (!controller.signal.aborted) setResult({ status: 'error' });
      },
    );
    return () => controller.abort();
  }, [revision]);

  useEffect(() => {
    if (result.status !== 'ready' || !result.data.some(({ status }) => status === 'Pending')) return;
    const timeout = window.setTimeout(() => setRevision((value) => value + 1), pendingRefreshMs);
    return () => window.clearTimeout(timeout);
  }, [result]);

  return {
    result,
    refresh() {
      setResult({ status: 'loading' });
      setRevision((value) => value + 1);
    },
  };
}
