import type { ImportBatchDetail, ImportBatchPage, ImportReviewRequest } from '../types/imports';
import { api } from './api';

const base = '/api/imports';

export const importService = {
  async list(page: number, signal: AbortSignal) {
    const { data } = await api.get<ImportBatchPage>(base, { params: { page }, signal });
    return data;
  },
  async get(id: string, signal: AbortSignal) {
    const { data } = await api.get<ImportBatchDetail>(`${base}/${id}`, { signal });
    return data;
  },
  async retry(id: string) {
    const { data } = await api.post<ImportBatchDetail>(`${base}/${id}/retry`);
    return data;
  },
  async resolve(id: string, item: number, request: ImportReviewRequest) {
    const { data } = await api.post<ImportBatchDetail>(`${base}/${id}/items/${item}/resolve`, request);
    return data;
  },
};
