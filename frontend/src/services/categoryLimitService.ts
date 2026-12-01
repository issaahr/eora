import { isAxiosError } from 'axios';

import type {
  CreateCategoryLimitRequest,
  MonthlyCategoryLimitUsage,
  UpdateCategoryLimitRequest,
} from '../types/categoryLimit';
import { api } from './api';

const path = '/api/category-limits';

export function isCategoryLimitConflict(error: unknown) {
  return isAxiosError(error) && error.response?.status === 409;
}

export function isStaleCategoryLimit(error: unknown) {
  return isAxiosError(error) && (error.response?.status === 404 || error.response?.status === 409);
}

function versionHeader(version: string) {
  return { headers: { 'X-Category-Limit-Version': version } };
}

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

  async update(categoryId: number, request: UpdateCategoryLimitRequest, version: string): Promise<void> {
    await api.put(`${path}/${categoryId}`, request, versionHeader(version));
  },

  async remove(categoryId: number, version: string): Promise<void> {
    await api.delete(`${path}/${categoryId}`, versionHeader(version));
  },
};
