import { useCallback, useEffect, useState } from 'react';

import { readApiFailure } from '../services/apiFailure';
import { importService } from '../services/importService';
import type {
  CardOperationDecision,
  ImportBatchDetail,
  ImportBatchPage,
  ImportReviewRequest,
  ReviewCardMonthBatchRequest,
  ReviewCardMonthRequest,
} from '../types/imports';

type Result<T> = { status: 'ready'; data: T } | { status: 'error' };
const loading = { status: 'loading' } as const;

export function useImports(page: number, batchId: string | undefined) {
  const [listRevision, setListRevision] = useState(0);
  const [detailRevision, setDetailRevision] = useState(0);
  const [list, setList] = useState<{ page: number; revision: number; result: Result<ImportBatchPage> }>();
  const [detail, setDetail] = useState<{ id: string; revision: number; result: Result<ImportBatchDetail> }>();
  const [busy, setBusy] = useState(false);
  const [demoError, setDemoError] = useState(false);
  const [actionError, setActionError] = useState<{ id: string; message: string }>();

  useEffect(() => {
    const controller = new AbortController();
    function save(result: Result<ImportBatchPage>) {
      if (!controller.signal.aborted) setList({ page, revision: listRevision, result });
    }
    void importService.list(page, controller.signal).then(
      (data) => save({ status: 'ready', data }),
      () => save({ status: 'error' }),
    );
    return () => controller.abort();
  }, [page, listRevision]);

  useEffect(() => {
    if (!batchId) return;
    const id = batchId;
    const controller = new AbortController();
    function save(result: Result<ImportBatchDetail>) {
      if (!controller.signal.aborted) setDetail({ id, revision: detailRevision, result });
    }
    void importService.get(id, controller.signal).then(
      (data) => save({ status: 'ready', data }),
      () => save({ status: 'error' }),
    );
    return () => controller.abort();
  }, [batchId, detailRevision]);

  const refreshList = useCallback(() => setListRevision((revision) => revision + 1), []);
  const refreshDetail = () => setDetailRevision((revision) => revision + 1);

  async function run(action: (id: string) => Promise<ImportBatchDetail>) {
    if (!batchId || busy) return false;
    setBusy(true);
    setActionError(undefined);
    try {
      const data = await action(batchId);
      setDetail({ id: batchId, revision: detailRevision, result: { status: 'ready', data } });
      refreshList();
      return true;
    } catch (error) {
      const { status, detail } = readApiFailure(error);
      setActionError({
        id: batchId,
        message:
          detail ||
          (status === 409
            ? 'A revisão mudou. Confira os dados atualizados do lote.'
            : 'Não foi possível concluir a ação. Tente novamente.'),
      });
      refreshDetail();
      refreshList();
      return false;
    } finally {
      setBusy(false);
    }
  }

  return {
    list: list?.page === page && list.revision === listRevision ? list.result : loading,
    detail: detail && detail.id === batchId && detail.revision === detailRevision ? detail.result : loading,
    busy,
    demoError,
    async loadMoreMatches(number: number) {
      if (busy || !detail || detail.id !== batchId || detail.result.status !== 'ready') return;
      const data = detail.result.data;
      const item = data.items.find((candidate) => candidate.number === number);
      const last = item?.matches[item.matches.length - 1];
      if (!item?.hasMoreMatches || !last) return;
      setBusy(true);
      setActionError(undefined);
      try {
        const page = await importService.getMatches(detail.id, number, last.id);
        const items = data.items.map((current) =>
          current === item
            ? { ...current, matches: [...current.matches, ...page.matches], hasMoreMatches: page.hasNext }
            : current,
        );
        setDetail((current) =>
          current === detail ? { ...detail, result: { status: 'ready', data: { ...data, items } } } : current,
        );
      } catch (error) {
        const failure = readApiFailure(error);
        setActionError({ id: detail.id, message: failure.detail || 'Não foi possível carregar as correspondências.' });
        if (failure.status === 409) refreshDetail();
      } finally {
        setBusy(false);
      }
    },
    async runDemo(cycle: 1 | 2) {
      if (busy) return undefined;
      setBusy(true);
      setDemoError(false);
      try {
        return await importService.runDemo(cycle);
      } catch {
        setDemoError(true);
        return undefined;
      } finally {
        setBusy(false);
      }
    },
    actionError: actionError?.id === batchId ? actionError?.message : undefined,
    refreshList,
    refreshDetail,
    reviewOperation: (number: number, decision: CardOperationDecision) =>
      run((id) => importService.reviewOperation(id, number, decision)),
    retry: () => run(importService.retry),
    resolve: (number: number, request: ImportReviewRequest) => run((id) => importService.resolve(id, number, request)),
    resolveSourceChange: (number: number, acceptUpdate: boolean, version: number) =>
      run((id) => importService.resolveSourceChange(id, number, acceptUpdate, version)),
    confirmBillingDate: (number: number, due: string) => run((id) => importService.confirmBillingDate(id, number, due)),
    reviewBillingMonth: (number: number, request: ReviewCardMonthRequest) =>
      run((id) => importService.reviewBillingMonth(id, number, request)),
    reviewBillingMonths: (request: ReviewCardMonthBatchRequest) =>
      run((id) => importService.reviewBillingMonths(id, request)),
  };
}
