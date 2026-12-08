import type { CategoryFilter, HistoryQuery } from '../types/history';
import { TransactionType } from '../types/transaction';
import { monthlyLink } from './reportingMonth';

export type HistoryLinkFilters = Partial<Pick<HistoryQuery, 'type' | 'category'>>;

export function historyLink(month: string, expenses = false, category: CategoryFilter = null) {
  const link = monthlyLink('/history', month);
  const search = new URLSearchParams(link.search);
  if (expenses) search.set('type', 'expense');
  if (category === 'uncategorized') search.set('uncategorized', 'true');
  else if (category !== null) search.set('categoryId', String(category));

  return { ...link, search: `?${search.toString()}` };
}

export function historyLinkFilters(search: URLSearchParams): HistoryLinkFilters {
  const categoryId = search.get('categoryId');
  let category: CategoryFilter = null;
  if (search.get('uncategorized') === 'true') category = 'uncategorized';
  else if (categoryId !== null && /^[1-9]\d*$/.test(categoryId) && Number(categoryId) <= 2147483647) {
    category = Number(categoryId);
  }

  return {
    type: search.get('type') === 'expense' ? TransactionType.Expense : null,
    category,
  };
}
