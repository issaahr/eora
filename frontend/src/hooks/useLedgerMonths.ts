import { useEffect, useState } from 'react';

import { getLedgerMonths } from '../services/monthlySummaryService';

type CalendarResult = { status: 'ready'; values: number[] } | { status: 'error' };

export function useLedgerMonths(year: number | null) {
  const [revision, setRevision] = useState(0);
  const [result, setResult] = useState<{ year: number; revision: number; value: CalendarResult }>();
  useEffect(() => {
    if (year === null) return;
    const controller = new AbortController();
    void getLedgerMonths(year, controller.signal)
      .then((values) => {
        if (!controller.signal.aborted) setResult({ year, revision, value: { status: 'ready', values } });
      })
      .catch(() => {
        if (!controller.signal.aborted) setResult({ year, revision, value: { status: 'error' } });
      });
    return () => controller.abort();
  }, [year, revision]);
  const current =
    result && result.year === year && result.revision === revision ? result.value : { status: 'loading' as const };
  return { ...current, retry: () => setRevision((value) => value + 1) };
}
