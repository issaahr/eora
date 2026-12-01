import { isAxiosError } from 'axios';
import { useEffect, useState } from 'react';

import { importService } from '../services/importService';
import type { ImportBatch, ImportBatchDetail, ImportReviewRequest } from '../types/imports';

type Result<T> = { status: 'ready'; data: T } | { status: 'error' };
const loading = { status: 'loading' } as const;

export function useImports(batchId: string | undefined) {
  const [listRevision, setListRevision] = useState(0);
  const [detailRevision, setDetailRevision] = useState(0);
  const [list, setList] = useState<{ revision: number; result: Result<ImportBatch[]> }>();
  const [detail, setDetail] = useState<{ id: string; revision: number; result: Result<ImportBatchDetail> }>();
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<{ id: string; message: string }>();

  useEffect(() => {
    const controller = new AbortController();
    function save(result: Result<ImportBatch[]>) {
      if (!controller.signal.aborted) setList({ revision: listRevision, result });
    }
    void importService.list(controller.signal).then(
      (data) => save({ status: 'ready', data }),
      () => save({ status: 'error' }),
    );
    return () => controller.abort();
  }, [listRevision]);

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

  const refreshList = () => setListRevision((revision) => revision + 1);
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
      const conflict = isAxiosError(error) && error.response?.status === 409;
      setActionError({
        id: batchId,
        message: conflict
          ? 'A revisão mudou. Confira os dados atualizados do lote.'
          : 'Não foi possível concluir a ação. Tente novamente.',
      });
      refreshDetail();
      refreshList();
      return false;
    } finally {
      setBusy(false);
    }
  }

  return {
    list: list?.revision === listRevision ? list.result : loading,
    detail: detail && detail.id === batchId && detail.revision === detailRevision ? detail.result : loading,
    busy,
    actionError: actionError?.id === batchId ? actionError?.message : undefined,
    refreshList,
    refreshDetail,
    retry: () => run(importService.retry),
    resolve: (number: number, request: ImportReviewRequest) => run((id) => importService.resolve(id, number, request)),
  };
}
