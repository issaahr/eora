import { useEffect, useState } from 'react';

import { categoryLimitService, isStaleCategoryLimit } from '../services/categoryLimitService';
import { historyService } from '../services/historyService';
import type { CategoryLimitUsage, CreateCategoryLimitRequest, MonthlyCategoryLimitUsage } from '../types/categoryLimit';
import type { Category } from '../types/history';

type Result<T> = { status: 'ready'; data: T } | { status: 'error' };
const loading = { status: 'loading' } as const;

export function useCategoryLimitUsage(month: string) {
  const [revision, setRevision] = useState(0);
  const [usage, setUsage] = useState<{ month: string; revision: number; result: Result<MonthlyCategoryLimitUsage> }>();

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

  return {
    usage: usage?.month === month && usage.revision === revision ? usage.result : loading,
    retryUsage: () => setRevision((value) => value + 1),
  };
}

export function useCategoryLimits(month: string) {
  const { usage, retryUsage } = useCategoryLimitUsage(month);
  const [catalogRevision, setCatalogRevision] = useState(0);
  const [catalog, setCatalog] = useState<{ revision: number; result: Result<Category[]> }>();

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

  async function changeExistingLimit(action: () => Promise<void>) {
    try {
      await action();
    } catch (error) {
      if (isStaleCategoryLimit(error)) retryUsage();
      throw error;
    }
    retryUsage();
  }

  return {
    usage,
    catalog: catalog?.revision === catalogRevision ? catalog.result : loading,
    retryUsage,
    retryCatalog: () => setCatalogRevision((value) => value + 1),
    async saveLimit(request: CreateCategoryLimitRequest, version?: string) {
      if (version !== undefined) {
        await changeExistingLimit(() =>
          categoryLimitService.update(request.categoryId, { amount: request.amount }, version),
        );
        return;
      }
      await categoryLimitService.create(request);
      retryUsage();
    },
    removeLimit(limit: CategoryLimitUsage) {
      return changeExistingLimit(() => categoryLimitService.remove(limit.categoryId, limit.version));
    },
  };
}
