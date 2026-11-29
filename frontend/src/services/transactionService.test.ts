import { beforeEach, expect, it, vi } from 'vitest';

import type { TransactionResponse } from '../types/transaction';
import { TransactionType } from '../types/transaction';
import { api } from './api';
import { transactionService } from './transactionService';

vi.mock('./api', () => ({ api: { get: vi.fn() } }));

beforeEach(() => vi.resetAllMocks());

function page(firstId: number, length: number): TransactionResponse[] {
  return Array.from({ length }, (_, index) => ({
    id: firstId + index,
    description: 'Lançamento fictício',
    amount: 25.01,
    type: TransactionType.Expense,
    personId: 1,
    personName: 'Pessoa fictícia',
    createdAt: '2026-10-01T00:00:00Z',
  }));
}

it.each([
  { url: '/api/Transaction', read: () => transactionService.getAll() },
  { url: '/api/Transaction/person/1', read: () => transactionService.getByPerson(1) },
])('lê todas as páginas de $url antes de devolver a lista', async ({ url, read }) => {
  const firstPage = page(1, 100);
  const secondPage = page(101, 5);
  vi.mocked(api.get).mockResolvedValueOnce({ data: firstPage }).mockResolvedValueOnce({ data: secondPage });

  expect(await read()).toEqual([...firstPage, ...secondPage]);
  expect(api.get).toHaveBeenNthCalledWith(1, url, { params: { page: 1, pageSize: 100 } });
  expect(api.get).toHaveBeenNthCalledWith(2, url, { params: { page: 2, pageSize: 100 } });
});
