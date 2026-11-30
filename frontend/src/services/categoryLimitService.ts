import type {
  CreateCategoryLimitRequest,
  MonthlyCategoryLimitUsage,
  UpdateCategoryLimitRequest,
} from '../types/categoryLimit';
import { api } from './api';

const path = '/api/category-limits';

export const categoryLimitService = {
  async getUsage(month: string, signal: AbortSignal): Promise<MonthlyCategoryLimitUsage> {
    const { data } = await api.get<MonthlyCategoryLimitUsage>(`${path}/usage`, {
      params: { month: `${month}-01` },
      signal,
    });
    return data;
  },

  async create(request: CreateCategoryLimitRequest): Promise<void> {
    await api.post(path, request);
  },

  async update(categoryId: number, request: UpdateCategoryLimitRequest): Promise<void> {
    await api.put(`${path}/${categoryId}`, request);
  },

  async remove(categoryId: number): Promise<void> {
    await api.delete(`${path}/${categoryId}`);
  },
};
