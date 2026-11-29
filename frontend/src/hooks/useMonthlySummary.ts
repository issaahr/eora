import { useEffect, useState } from 'react';

import { getMonthlySummary } from '../services/monthlySummaryService';
import type { MonthlySummary } from '../types/monthlySummary';

type SummaryResult = { status: 'ready'; data: MonthlySummary } | { status: 'error' };

export function useMonthlySummary(month: string) {
  const [revision, setRevision] = useState(0);
  const [result, setResult] = useState<{ month: string; revision: number; value: SummaryResult }>();

  useEffect(() => {
    const controller = new AbortController();

    async function loadSummary() {
      try {
        const data = await getMonthlySummary(month, controller.signal);
        if (!controller.signal.aborted) setResult({ month, revision, value: { status: 'ready', data } });
      } catch {
        if (!controller.signal.aborted) setResult({ month, revision, value: { status: 'error' } });
      }
    }

    void loadSummary();
    return () => controller.abort();
  }, [month, revision]);

  const current =
    result?.month === month && result.revision === revision ? result.value : { status: 'loading' as const };
  return { result: current, retry: () => setRevision((value) => value + 1) };
}
