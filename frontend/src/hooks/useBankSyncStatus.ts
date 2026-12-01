import { useEffect, useState } from 'react';

import { importService } from '../services/importService';
import type { BankSyncStatus } from '../types/imports';

type Result = { status: 'loading' | 'error' } | { status: 'ready'; data: BankSyncStatus[] };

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

  return {
    result,
    refresh() {
      setResult({ status: 'loading' });
      setRevision((value) => value + 1);
    },
  };
}
