import { useEffect, useState } from 'react';

import { getLedgerMonths, getMonthlySummary } from '../services/monthlySummaryService';
import type { MonthlySummary } from '../types/monthlySummary';

type SummaryResult = { status: 'ready'; data: MonthlySummary; isNewMonth: boolean } | { status: 'error' };

export function useMonthlySummary(month: string, currentMonth: string) {
  const [revision, setRevision] = useState(0);
  const [result, setResult] = useState<{ month: string; revision: number; value: SummaryResult }>();

  useEffect(() => {
    const controller = new AbortController();

    async function loadSummary() {
      try {
        const data = await getMonthlySummary(month, controller.signal);
        const [year, monthNumber] = month.split('-').map(Number);
        const isNewMonth =
          month === currentMonth &&
          data.incomeDecimal === '0.00' &&
          data.expenseDecimal === '0.00' &&
          !(await getLedgerMonths(year, controller.signal)).includes(monthNumber);
        if (!controller.signal.aborted) setResult({ month, revision, value: { status: 'ready', data, isNewMonth } });
      } catch {
        if (!controller.signal.aborted) setResult({ month, revision, value: { status: 'error' } });
      }
    }

    void loadSummary();
    return () => controller.abort();
  }, [month, currentMonth, revision]);

  const current =
    result?.month === month && result.revision === revision ? result.value : { status: 'loading' as const };
  return { result: current, retry: () => setRevision((value) => value + 1) };
}
