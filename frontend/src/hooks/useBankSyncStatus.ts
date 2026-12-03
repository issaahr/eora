import { useEffect, useRef, useState } from 'react';

import { importService } from '../services/importService';
import type { BankSyncStatus } from '../types/imports';

type Result = { status: 'loading' | 'error' } | { status: 'ready'; data: BankSyncStatus[] };
const pendingRefreshMs = 5000;

export function useBankSyncStatus(onRead?: () => void) {
  const [result, setResult] = useState<Result>({ status: 'loading' });
  const [revision, setRevision] = useState(0);
  const previousReads = useRef<Map<string, string | null>>(undefined);

  useEffect(() => {
    const controller = new AbortController();
    void importService.getBankSyncStatus(controller.signal).then(
      (data) => {
        if (controller.signal.aborted) return;
        const previous = previousReads.current;
        previousReads.current = new Map(data.map(({ sourceId, lastSuccessAt }) => [sourceId, lastSuccessAt]));
        setResult({ status: 'ready', data });
        if (
          previous &&
          data.some(({ sourceId, lastSuccessAt }) => lastSuccessAt && lastSuccessAt !== previous.get(sourceId))
        ) {
          onRead?.();
        }
      },
      () => {
        if (!controller.signal.aborted) setResult({ status: 'error' });
      },
    );
    return () => controller.abort();
  }, [onRead, revision]);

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
