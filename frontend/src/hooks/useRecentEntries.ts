import { useEffect, useState } from 'react';

import { historyService } from '../services/historyService';
import type { AccountTransaction } from '../types/history';

type RecentEntries = { status: 'ready'; items: AccountTransaction[] } | { status: 'error' };

export function useRecentEntries(month: string) {
  const [revision, setRevision] = useState(0);
  const [loaded, setLoaded] = useState<{ month: string; revision: number; result: RecentEntries }>();
  useEffect(() => {
    const controller = new AbortController();
    const query = { month, page: 1, accountId: null, category: null, type: null, pendingCategoryReview: false };
    void historyService.getHistory(query, controller.signal).then(
      ({ items }) => {
        if (!controller.signal.aborted)
          setLoaded({ month, revision, result: { status: 'ready', items: items.slice(0, 4) } });
      },
      () => {
        if (!controller.signal.aborted) setLoaded({ month, revision, result: { status: 'error' } });
      },
    );
    return () => controller.abort();
  }, [month, revision]);
  const result =
    loaded?.month === month && loaded.revision === revision ? loaded.result : { status: 'loading' as const };
  return { result, retry: () => setRevision((value) => value + 1) };
}
