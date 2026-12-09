import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, useNavigate } from 'react-router-dom';
import { beforeAll, beforeEach, expect, it, vi } from 'vitest';

import { App } from '../App';
import { api } from '../services/api';
import type { MonthlySummary } from '../types/monthlySummary';
import type { SavingsGoal } from '../types/savingsGoal';
import { TransactionType } from '../types/transaction';
import { offsetMonth, todayInFortaleza } from '../utils/calendar';

vi.mock('../services/api', () => ({ api: { get: vi.fn() } }));
vi.mock('../services/sessionService', () => ({
  sessionService: {
    get: async () => ({ username: 'titular fictício', expiresAt: new Date(Date.now() + 600_000).toISOString() }),
  },
}));

const market = { categoryId: 2, categoryName: 'Mercado', expenseDecimal: '30.35' };
const summary: MonthlySummary = {
  month: '2026-11-01',
  incomeDecimal: '70368744177664.01',
  expenseDecimal: '35.45',
  netMovementDecimal: '70368744177628.56',
  uncategorizedExpenseDecimal: '5.10',
  categories: [market],
  comparison: {
    previousMonth: '2026-10-01',
    categoryChanges: [],
    largestIncreases: [
      { ...market, currentExpenseDecimal: '30.35', previousExpenseDecimal: '20.10', changeDecimal: '10.25' },
    ],
  },
};

const emptyHistory = {
  items: [],
  totalCount: 0,
  page: 1,
  pageSize: 20,
  incomeDecimal: '0.00',
  expenseDecimal: '0.00',
  netMovementDecimal: '0.00',
};

function BackButton() {
  const navigate = useNavigate();
  return <button onClick={() => void navigate(-1)}>Voltar no navegador</button>;
}

beforeAll(async () => {
  // A compilação inicial da rota não faz parte do comportamento financeiro verificado aqui.
  await import('./SummaryPage');
});
beforeEach(() => vi.resetAllMocks());

it('abre no Resumo no mês de Fortaleza e exibe os valores com centavos', async () => {
  const goal = {
    id: 18,
    name: 'Viagem',
    targetAmountDecimal: '1200.00',
    targetDate: '2027-02-28',
    reservedAmountDecimal: '300.00',
    remainingAmountDecimal: '900.00',
    progressPercent: 25,
    monthlyAmountDecimal: '300.00',
    status: 'Active',
    version: 'goal-version',
  } satisfies SavingsGoal;
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/savings-goals') return { data: [goal] };
    if (url === '/api/category-limits/usage')
      return {
        data: {
          month: summary.month,
          items: [
            {
              categoryId: 2,
              categoryName: 'Mercado',
              amountDecimal: '25.00',
              spentDecimal: '30.35',
              remainingDecimal: '0.00',
              exceededDecimal: '5.35',
              version: 'version',
            },
          ],
        },
      };
    return { data: summary };
  });
  await act(async () => {
    render(
      <MemoryRouter>
        <App />
      </MemoryRouter>,
    );
  });

  expect(await screen.findByRole('region', { name: 'Totais do mês' })).toHaveTextContent(/70\.368\.744\.177\.664,01/);
  expect(screen.getByRole('link', { name: 'Resumo' })).toHaveAttribute('aria-current', 'page');
  expect(api.get).toHaveBeenCalledWith(
    '/api/transaction/history/insights',
    expect.objectContaining({
      params: { month: `${todayInFortaleza().slice(0, 7)}-01` },
    }),
  );
  expect(screen.getByText('Despesas', { selector: 'dt' })).toBeVisible();
  expect(screen.queryByRole('link', { name: 'Despesas' })).not.toBeInTheDocument();
  const categoryPanel = within(screen.getByRole('region', { name: 'Despesas por categoria' }));
  expect(categoryPanel.getByText('86%')).toBeVisible();
  expect(categoryPanel.getByText('14%')).toBeVisible();
  expect(categoryPanel.getByRole('link', { name: 'Sem categoria' })).toBeVisible();
  expect(screen.getByRole('region', { name: 'Maiores altas de gastos' })).toHaveTextContent(/10,25/);
  const savings = await screen.findByRole('region', { name: 'Progresso atual das metas' });
  expect(savings).toHaveTextContent(/900,00 restantes/);
  expect(savings).toHaveTextContent('Prazo em 28/02/2027');
  expect(within(savings).getByRole('link', { name: 'Gerenciar metas' })).toHaveAttribute('href', '/goals');
  const limits = screen.getByRole('region', { name: 'Limites do mês' });
  expect(limits).toHaveTextContent(/5,35 excedidos/);
  expect(within(limits).getByRole('link', { name: 'Gerenciar limites' })).toHaveAttribute(
    'href',
    `/limits?mes=${todayInFortaleza().slice(0, 7)}`,
  );
});

it('mostra carregamento, erro, nova tentativa e mês sem receitas ou despesas', async () => {
  const user = userEvent.setup();
  let rejectLoad: ((error: Error) => void) | undefined;
  let monthLoads = 0;
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/savings-goals') return { data: [] };
    if (url === '/api/category-limits/usage') return { data: { items: [] } };
    if (url === '/api/transaction/history/months') return { data: [11, 12] };
    monthLoads++;
    if (monthLoads === 1) {
      return new Promise<never>((_resolve, reject) => {
        rejectLoad = reject;
      });
    }
    if (monthLoads === 2) return { data: summary };
    return {
      data: {
        ...summary,
        month: '2026-12-01',
        incomeDecimal: '0.00',
        expenseDecimal: '0.00',
        netMovementDecimal: '0.00',
        uncategorizedExpenseDecimal: '0.00',
        categories: [],
        comparison: null,
      },
    };
  });
  render(
    <MemoryRouter initialEntries={['/summary?month=2026-11']}>
      <App />
    </MemoryRouter>,
  );

  expect(await screen.findByText('Carregando resumo do mês…')).toBeVisible();
  await waitFor(() => expect(rejectLoad).toBeDefined());
  await act(async () => {
    rejectLoad?.(new Error('Falha na consulta'));
  });
  expect(await screen.findByRole('alert')).toHaveTextContent('Não foi possível carregar');
  await user.click(screen.getByRole('button', { name: 'Tentar novamente' }));
  expect(screen.getByRole('heading', { name: /^Balanço/ })).toHaveFocus();
  expect(await screen.findByRole('region', { name: 'Totais do mês' })).toBeVisible();
  await user.click(screen.getByRole('button', { name: 'Escolher mês e ano' }));
  const picker = await screen.findByRole('dialog', { name: 'Escolher mês e ano' });
  expect(within(picker).getByRole('tab', { name: 'Período' })).toBeDisabled();
  await user.click(within(picker).getByRole('checkbox', { name: 'Comparar com outubro' }));
  await user.click(within(picker).getByRole('tab', { name: 'Ano' }));
  await user.click(within(picker).getByRole('button', { name: '2026' }));
  await user.click(within(picker).getByRole('button', { name: 'dezembro de 2026' }));

  expect(await screen.findByRole('region', { name: 'Totais do mês' })).toHaveTextContent(/0,00/);
  expect(screen.getByText('Sem receita consolidada neste mês.')).toBeVisible();
  expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  expect(screen.queryByRole('region', { name: 'Despesas por categoria' })).not.toBeInTheDocument();
  expect(screen.queryByRole('region', { name: 'Maiores altas de gastos' })).not.toBeInTheDocument();
  expect(api.get).toHaveBeenCalledWith(
    '/api/transaction/history/insights',
    expect.objectContaining({
      params: { month: '2026-12-01' },
    }),
  );
});

it('oferece o mês anterior e o próximo na virada do ano', async () => {
  const user = userEvent.setup();
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/savings-goals') return { data: [] };
    if (url === '/api/category-limits/usage') return { data: { items: [] } };
    return { data: summary };
  });
  render(
    <MemoryRouter initialEntries={['/summary?month=2027-01']}>
      <App />
    </MemoryRouter>,
  );

  expect(await screen.findByRole('button', { name: 'fevereiro de 2027' })).toBeVisible();
  await user.click(screen.getByRole('button', { name: 'dezembro de 2026' }));
  expect(screen.getByRole('heading', { level: 1, name: /Balanço de dezembro/ })).toBeVisible();
  expect(api.get).toHaveBeenCalledWith(
    '/api/transaction/history/insights',
    expect.objectContaining({ params: { month: '2026-12-01' } }),
  );
});

it.each([
  { link: 'Ver Livro-caixa do mês', filters: {}, label: 'Todas as categorias' },
  { link: 'Mercado', filters: { type: TransactionType.Expense, categoryId: 2 }, label: 'Categoria · Mercado' },
  { link: 'Sem categoria', filters: { type: TransactionType.Expense, uncategorized: true }, label: 'Sem categoria' },
])('abre o Livro-caixa com o mês e os filtros do link $link', async ({ link, filters, label }) => {
  const user = userEvent.setup();
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/savings-goals') return { data: [] };
    if (url === '/api/category-limits/usage') return { data: { items: [] } };
    if (url === '/api/transaction/history/insights') return { data: summary };
    if (url === '/api/category') return { data: [{ id: 2, name: 'Mercado' }] };
    if (url === '/api/account') return { data: [] };
    return { data: emptyHistory };
  });
  render(
    <MemoryRouter initialEntries={['/summary?month=2026-11']}>
      <App />
      <BackButton />
    </MemoryRouter>,
  );

  const [target] = await screen.findAllByRole('link', { name: link });
  await user.click(target);
  expect(await screen.findByRole('heading', { name: 'Livro-caixa' })).toBeVisible();
  expect(screen.getByRole('button', { name: 'Escolher mês e ano' })).toHaveTextContent('nov');
  await waitFor(() => expect(screen.getByRole('combobox', { name: 'Filtrar por categoria' })).toHaveTextContent(label));
  expect(api.get).toHaveBeenCalledWith(
    '/api/transaction/history/paged',
    expect.objectContaining({
      params: { month: '2026-11-01', page: 1, accountId: null, ...filters },
    }),
  );

  await user.click(screen.getByRole('button', { name: 'Voltar no navegador' }));
  await waitFor(() =>
    expect(vi.mocked(api.get).mock.calls.filter(([url]) => url === '/api/transaction/history/insights')).toHaveLength(
      2,
    ),
  );
  expect(screen.getByRole('heading', { level: 1, name: /Balanço de novembro/ })).toBeVisible();
});

it('leva o mês do Livro-caixa a Limites e recupera a seleção anterior ao voltar', async () => {
  const user = userEvent.setup();
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/transaction/history/insights') return { data: summary };
    if (url === '/api/category-limits/usage') return { data: { items: [] } };
    if (url === '/api/transaction/history/paged') return { data: emptyHistory };
    return { data: [] };
  });
  render(
    <MemoryRouter initialEntries={['/summary?month=2026-11']}>
      <App />
      <BackButton />
    </MemoryRouter>,
  );
  await user.click(await screen.findByRole('link', { name: 'Livro-caixa' }));
  await user.click(await screen.findByRole('button', { name: 'outubro de 2026' }));
  await user.click(screen.getByRole('button', { name: 'Voltar no navegador' }));
  await user.click(await screen.findByRole('button', { name: 'outubro de 2026' }));
  await user.click(screen.getByRole('button', { name: 'setembro de 2026' }));
  await user.click(screen.getByRole('link', { name: 'Resumo' }));
  const limits = await screen.findByRole('link', { name: 'Gerenciar limites' });
  expect(limits).toHaveAttribute('href', '/limits?mes=2026-09');
  await user.click(limits);
  expect(await screen.findByRole('heading', { name: 'Limites de setembro de 2026' })).toBeVisible();
});

it('abre o estado de início somente no mês atual sem lançamentos ativos e aponta para o livro anterior', async () => {
  const month = todayInFortaleza().slice(0, 7);
  const previous = offsetMonth(month, -1)!;
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url.endsWith('/months') || url.endsWith('/savings-goals')) return { data: [] };
    if (url.endsWith('/paged')) return { data: emptyHistory };
    if (url.endsWith('/usage')) return { data: { items: [] } };
    return {
      data: {
        ...summary,
        month: month + '-01',
        incomeDecimal: '0.00',
        expenseDecimal: '0.00',
        netMovementDecimal: '0.00',
        categories: [],
        comparison: null,
      },
    };
  });
  render(
    <MemoryRouter initialEntries={['/summary?mes=' + month]}>
      <App />
    </MemoryRouter>,
  );
  expect(await screen.findByText('A despensa está vazia.')).toBeVisible();
  expect(screen.getByRole('link', { name: /Revisar .* no Livro-caixa/ })).toHaveAttribute(
    'href',
    '/history?mes=' + previous,
  );
  expect(await screen.findByText('Nenhum lançamento neste mês.')).toBeVisible();
  expect(api.get).toHaveBeenCalledWith(
    '/api/transaction/history/paged',
    expect.objectContaining({ params: expect.objectContaining({ month: previous + '-01' }) }),
  );
});
