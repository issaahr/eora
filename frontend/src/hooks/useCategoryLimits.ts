import { useEffect, useState } from 'react';

import { categoryLimitService } from '../services/categoryLimitService';
import { historyService } from '../services/historyService';
import type { CreateCategoryLimitRequest, MonthlyCategoryLimitUsage } from '../types/categoryLimit';
import type { Category } from '../types/history';

type Result<T> = { status: 'ready'; data: T } | { status: 'error' };
const loading = { status: 'loading' } as const;

export function useCategoryLimits(month: string) {
  const [revision, setRevision] = useState(0);
  const [catalogRevision, setCatalogRevision] = useState(0);
  const [usage, setUsage] = useState<{ month: string; revision: number; result: Result<MonthlyCategoryLimitUsage> }>();
  const [catalog, setCatalog] = useState<{ revision: number; result: Result<Category[]> }>();

  useEffect(() => {
    const controller = new AbortController();
    const saveResult = (result: Result<MonthlyCategoryLimitUsage>) => {
      if (!controller.signal.aborted) setUsage({ month, revision, result });
    };

    void categoryLimitService.getUsage(month, controller.signal).then(
      (data) => saveResult({ status: 'ready', data }),
      () => saveResult({ status: 'error' }),
    );
    return () => controller.abort();
  }, [month, revision]);

  useEffect(() => {
    const controller = new AbortController();
    const saveResult = (result: Result<Category[]>) => {
      if (!controller.signal.aborted) setCatalog({ revision: catalogRevision, result });
    };

    void historyService.getCategories(controller.signal).then(
      (data) => saveResult({ status: 'ready', data }),
      () => saveResult({ status: 'error' }),
    );
    return () => controller.abort();
  }, [catalogRevision]);

  const retryUsage = () => setRevision((value) => value + 1);

  return {
    usage: usage?.month === month && usage.revision === revision ? usage.result : loading,
    catalog: catalog?.revision === catalogRevision ? catalog.result : loading,
    retryUsage,
    retryCatalog: () => setCatalogRevision((value) => value + 1),
    async saveLimit(request: CreateCategoryLimitRequest, editing: boolean) {
      if (editing) {
        await categoryLimitService.update(request.categoryId, { amount: request.amount });
      } else {
        await categoryLimitService.create(request);
      }
      retryUsage();
    },
    async removeLimit(categoryId: number) {
      await categoryLimitService.remove(categoryId);
      retryUsage();
    },
  };
}
