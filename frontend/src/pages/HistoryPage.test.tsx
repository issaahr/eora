import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';

import { App } from '../App';
import { api } from '../services/api';
import type { AccountTransaction, HistoryQuery, ManualTransactionRequest, MonthlyHistory } from '../types/history';
import { TransactionType } from '../types/transaction';
import { monthLabel, todayInFortaleza } from '../utils/calendar';
import { HistoryPage } from './HistoryPage';

vi.mock('../services/api', () => ({
  api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() },
}));

vi.mock('../services/sessionService', () => ({
  sessionService: {
    get: async () => ({ username: 'titular fictício', expiresAt: new Date(Date.now() + 600_000).toISOString() }),
  },
}));

beforeEach(() => vi.resetAllMocks());
afterEach(() => vi.unstubAllGlobals());

async function openNewEntry(user: ReturnType<typeof userEvent.setup>) {
  const trigger = screen.getByRole('button', { name: 'Novo lançamento' });
  await waitFor(() => expect(trigger).toBeEnabled());
  await user.click(trigger);
  return within(await screen.findByRole('dialog', { name: 'Novo lançamento' }));
}

async function chooseHistoryMonth(user: ReturnType<typeof userEvent.setup>, month: string) {
  await user.click(screen.getByRole('button', { name: /Escolher mês e ano/ }));
  const picker = within(screen.getByRole('dialog', { name: 'Escolher mês e ano' }));
  await user.click(picker.getByRole('tab', { name: 'Ano' }));
  await user.click(picker.getByRole('button', { name: month.slice(0, 4) }));
  await user.click(picker.getByRole('button', { name: monthLabel(month) }));
}

function monthlyTotal(label: string) {
  const totals = within(screen.getByRole('region', { name: 'Totais do mês' }));
  return within(totals.getByText(label).closest('div')!).getByRole('definition');
}

function historyPage(items: AccountTransaction[] = []): MonthlyHistory {
  return {
    items,
    page: 1,
    pageSize: 20,
    totalCount: items.length,
    incomeDecimal: '0.00',
    expenseDecimal: '0.00',
    netMovementDecimal: '0.00',
  };
}

const noCategory = {
  version: 17,
  categoryId: null,
  categoryName: null,
  categoryManuallySet: false,
};

function setDesktop(desktop: boolean) {
  vi.stubGlobal(
    'matchMedia',
    vi.fn().mockImplementation((media: string) => ({
      matches: desktop,
      media,
      addEventListener: vi.fn(),
      removeEventListener: vi.fn(),
    })),
  );
}

it.each([true, false])('edita os campos do importado conforme o vínculo bancário (%s)', async (bankLinked) => {
  vi.mocked(api.put).mockClear();
  setDesktop(true);
  const entry: AccountTransaction = {
    ...noCategory,
    id: 7,
    accountId: 1,
    accountName: 'Conta fictícia',
    description: 'Mercado',
    amount: 50.25,
    amountDecimal: '50.25',
    transactionDate: '2026-10-01',
    type: TransactionType.Expense,
    isManualExpense: true,
    isManualIncome: false,
    isImported: true,
    isBankLinked: bankLinked,
    billingForecastMonth: '2026-10-01',
  };
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/account') return { data: [{ id: 1, name: entry.accountName }] };
    if (url === '/api/category') return { data: [] };
    return { data: historyPage([entry]) };
  });
  render(
    <MemoryRouter initialEntries={['/history?mes=2026-10']}>
      <HistoryPage />
    </MemoryRouter>,
  );
  await userEvent.setup().click(await screen.findByRole('button', { name: 'Editar Mercado' }));
  const amount = screen.getByLabelText('Valor (R$)');
  expect(amount).toHaveValue('50,25');
  expect((amount as HTMLInputElement).readOnly).toBe(bankLinked);
  const user = userEvent.setup();
  if (!bankLinked) {
    await user.clear(amount);
    await user.type(amount, '48,19');
  }
  const description = screen.getByLabelText('Descrição');
  await user.clear(description);
  await user.type(description, 'Compra revisada');
  fireEvent.change(screen.getByLabelText('Data da movimentação'), { target: { value: '2026-11-01' } });
  await user.click(screen.getByRole('button', { name: 'Salvar alterações' }));
  expect(await screen.findByText(/Revise o mês da fatura antes/)).toBeVisible();
  expect(api.put).not.toHaveBeenCalled();
  fireEvent.change(screen.getByLabelText('Data da movimentação'), { target: { value: '2026-10-02' } });
  await user.click(screen.getByRole('button', { name: 'Salvar alterações' }));
  await waitFor(() =>
    expect(api.put).toHaveBeenCalledWith(
      '/api/transaction/7/imported',
      { description: 'Compra revisada', transactionDate: '2026-10-02', amount: bankLinked ? '50.25' : '48.19' },
      { headers: { 'X-Transaction-Version': entry.version } },
    ),
  );
});

it('corrige o mês estimado no Histórico e carrega o mês escolhido', async () => {
  setDesktop(true);
  const entry: AccountTransaction = {
    ...noCategory,
    id: 36,
    accountId: 1,
    accountName: 'Cartão fictício',
    description: 'Compra fictícia revisável',
    transactionDate: '2026-10-09',
    amount: 35,
    amountDecimal: '35.00',
    type: TransactionType.Expense,
    isManualExpense: false,
    isManualIncome: false,
    canReviewBillingMonth: true,
    isBillingPending: true,
    billingForecastMonth: '2026-11-01',
    billingForecastEvidence: 'MovementDate',
  };
  let reviewed = false;
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data:
      url === '/api/transaction/history/paged'
        ? historyPage([reviewed ? { ...entry, reviewedBillingMonth: '2026-12-01' } : entry])
        : [],
  }));
  vi.mocked(api.post).mockImplementation(async () => {
    reviewed = true;
    return { data: undefined };
  });
  const user = userEvent.setup();
  render(
    <MemoryRouter initialEntries={['/history?mes=2026-11']}>
      <HistoryPage />
    </MemoryRouter>,
  );
  expect(await screen.findByText(/Mês estimado/)).toHaveTextContent('Data da movimentação');
  await user.click(screen.getByRole('button', { name: 'Alterar ou confirmar mês' }));
  const form = within(screen.getByRole('dialog', { name: 'Mês da fatura' }));
  fireEvent.change(form.getByLabelText('Mês da fatura'), { target: { value: '2026-12' } });
  await user.click(form.getByRole('button', { name: 'Salvar mês' }));
  expect(api.post).toHaveBeenCalledWith('/api/transaction/36/billing-month', { month: '2026-12-01', version: 17 });
  expect(await screen.findByText(/Mês confirmado/)).toBeVisible();
  expect(api.get).toHaveBeenLastCalledWith(
    '/api/transaction/history/paged',
    expect.objectContaining({ params: expect.objectContaining({ month: '2026-12-01' }) }),
  );
});

it.each([true, false])('revisa classificações, com desktop=%s', async (desktop) => {
  setDesktop(desktop);
  const user = userEvent.setup();
  const expense: AccountTransaction = {
    ...noCategory,
    id: 16,
    accountId: 1,
    accountName: 'Carteira fictícia',
    description: 'Mercado fictício',
    transactionDate: '2026-10-05',
    amount: 83.42,
    amountDecimal: '83.42',
    type: TransactionType.Expense,
    isManualIncome: false,
    isManualExpense: false,
    categoryId: 5,
    categoryName: 'Mercado',
  };
  const uncategorized = { ...expense, ...noCategory, id: 17, description: 'Padaria fictícia' };
  const pending = [expense, uncategorized];
  let rejectQueue!: (reason: Error) => void;
  let firstRequest = true;
  vi.mocked(api.get).mockImplementation(async (url, config) => {
    if (url === '/api/transaction/history/months') return { data: [] };
    if (url === '/api/category') return { data: [{ id: 5, name: 'Mercado' }] };
    if (url === '/api/account') return { data: [{ id: 1, name: 'Carteira fictícia' }] };
    const params = config?.params as Pick<HistoryQuery, 'pendingCategoryReview'> | undefined;
    if (!params?.pendingCategoryReview) return { data: historyPage() };
    expect(params).toEqual({ month: '2026-10-01', page: 1, accountId: null, pendingCategoryReview: true });
    if (firstRequest) {
      firstRequest = false;
      return new Promise((_, reject) => {
        rejectQueue = reject;
      });
    }
    return { data: historyPage(pending) };
  });
  vi.mocked(api.put).mockImplementation(async () => {
    pending.shift();
    return { data: {} };
  });

  render(
    <MemoryRouter initialEntries={['/history?mes=2026-10']}>
      <HistoryPage initialFilters={{ type: TransactionType.Income, category: 5 }} />
    </MemoryRouter>,
  );
  if (!desktop) await user.click(screen.getByRole('button', { name: 'Ações' }));
  const review = screen.getByRole('button', { name: 'Revisar classificações' });
  await user.click(review);
  expect(review).toHaveAttribute('aria-pressed', 'true');
  expect(await screen.findByRole('progressbar', { name: 'Carregando classificações' })).toBeVisible();
  await act(async () => rejectQueue(new Error('Falha fictícia')));
  expect(await screen.findByText('Não foi possível carregar as classificações.')).toBeVisible();
  await user.click(screen.getByRole('button', { name: 'Tentar novamente' }));

  const entries = within(await screen.findByRole(desktop ? 'table' : 'list', { name: 'Lançamentos do mês' }));
  await user.click(entries.getByRole('button', { name: 'Sugestão · Mercado · Classificar Mercado fictício' }));
  const dialog = within(screen.getByRole('dialog', { name: 'Classificar lançamento' }));
  expect(dialog.getByRole('combobox', { name: 'Categoria' })).toHaveTextContent('Mercado');
  await user.click(dialog.getByRole('button', { name: 'Salvar categoria' }));
  expect(await screen.findByText('Classificação revisada.')).toBeVisible();
  expect(api.put).toHaveBeenCalledWith(
    '/api/transaction/16/category',
    { categoryId: 5 },
    {
      headers: { 'X-Transaction-Version': 17 },
    },
  );
  expect(screen.queryByText('Mercado fictício')).not.toBeInTheDocument();

  await user.click(await screen.findByRole('button', { name: 'Sem categoria · Classificar Padaria fictícia' }));
  await user.click(screen.getByRole('button', { name: 'Salvar categoria' }));
  expect(await screen.findByText('Nenhuma classificação pendente neste mês.')).toBeVisible();
  expect(api.put).toHaveBeenCalledWith(
    '/api/transaction/17/category',
    { categoryId: null },
    {
      headers: { 'X-Transaction-Version': 17 },
    },
  );
  await user.click(review);
  expect(review).toHaveAttribute('aria-pressed', 'false');
  if (!desktop) await user.click(screen.getByRole('button', { name: /^Filtros/ }));
  expect(screen.getByRole('combobox', { name: 'Filtrar por tipo' })).toHaveTextContent('Receita');
});

it('preserva o formulário após conflito e exige reabrir a versão atual', async () => {
  const user = userEvent.setup();
  const expense: AccountTransaction = {
    ...noCategory,
    id: 7,
    accountId: 1,
    accountName: 'Carteira',
    description: 'Mercado',
    amount: 23.45,
    amountDecimal: '23.45',
    transactionDate: todayInFortaleza(),
    type: TransactionType.Expense,
    isManualExpense: true,
    isManualIncome: false,
  };
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/category') return { data: [] };
    if (url === '/api/account') return { data: [{ id: 1, name: 'Carteira' }] };
    return { data: historyPage([expense]) };
  });
  vi.mocked(api.put).mockRejectedValueOnce({ isAxiosError: true, response: { status: 409 } });

  render(
    <MemoryRouter>
      <HistoryPage />
    </MemoryRouter>,
  );
  await user.click(await screen.findByRole('button', { name: 'Editar Mercado' }));
  const form = within(screen.getByRole('form', { name: 'Editar despesa' }));
  const description = form.getByLabelText('Descrição');
  await user.clear(description);
  await user.type(description, 'Mercado da semana');
  await user.click(form.getByRole('button', { name: 'Salvar alterações' }));

  expect(await form.findByRole('alert')).toHaveTextContent('Feche e reabra');
  expect(description).toHaveValue('Mercado da semana');
  expect(form.getByRole('button', { name: 'Salvar alterações' })).toBeDisabled();
});

it('preserva os centavos ao mover uma despesa para outro mês e atualiza o histórico após excluir', async () => {
  const user = userEvent.setup();
  const largeAmount = '70368744177664.01';
  let expense: AccountTransaction | undefined = {
    ...noCategory,
    id: 7,
    accountId: 1,
    accountName: 'Carteira',
    description: 'Mercado',
    transactionDate: '2024-02-29',
    amount: Number(largeAmount),
    amountDecimal: largeAmount,
    type: TransactionType.Expense,
    isManualIncome: false,
    isManualExpense: true,
  };

  vi.mocked(api.get).mockImplementation(async (url, config) => {
    if (url === '/api/transaction/history/months') return { data: [] };
    if (url === '/api/category') return { data: [] };
    if (url === '/api/account') return { data: [{ id: 1, name: 'Carteira' }] };

    const query = config?.params as HistoryQuery | undefined;
    const item = expense && query?.month === `${expense.transactionDate.slice(0, 7)}-01` ? expense : undefined;
    return { data: historyPage(item ? [item] : []) };
  });
  vi.mocked(api.put).mockImplementation(async (_url, payload) => {
    if (!expense) throw new Error('Despesa de teste ausente.');
    const { amount, ...fields } = payload as ManualTransactionRequest;
    expense = { ...expense, ...fields, amount: Number(amount), amountDecimal: amount };
    return { data: expense };
  });
  vi.mocked(api.delete).mockImplementation(async () => {
    expense = undefined;
    return { data: undefined };
  });

  render(
    <MemoryRouter>
      <HistoryPage />
    </MemoryRouter>,
  );
  const history = within(screen.getByRole('region', { name: 'Histórico do mês' }));
  await chooseHistoryMonth(user, '2024-02');

  const initialRow = await history.findByRole('row', { name: /29\/02\/2024.*Mercado/ });
  expect(initialRow).toHaveTextContent('70.368.744.177.664,01');
  await user.click(within(initialRow).getByRole('button', { name: 'Editar Mercado' }));
  const edit = within(screen.getByRole('form', { name: 'Editar despesa' }));
  expect(edit.getByLabelText('Valor (R$)')).toHaveValue('70368744177664,01');
  fireEvent.change(edit.getByLabelText('Data da movimentação'), { target: { value: '2024-03-01' } });
  await user.click(edit.getByRole('button', { name: 'Salvar alterações' }));

  await waitFor(() =>
    expect(api.put).toHaveBeenCalledWith(
      '/api/transaction/manual-expense/7',
      {
        accountId: 1,
        description: 'Mercado',
        transactionDate: '2024-03-01',
        amount: largeAmount,
      },
      { headers: { 'X-Transaction-Version': 17 } },
    ),
  );
  await history.findByText('Nenhum lançamento neste mês.');
  expect(screen.getByRole('button', { name: 'Escolher mês e ano' })).toHaveTextContent('fev');
  await chooseHistoryMonth(user, '2024-03');
  const movedRow = await history.findByRole('row', { name: /01\/03\/2024.*Mercado/ });
  expect(movedRow).toHaveTextContent('70.368.744.177.664,01');

  await user.click(within(movedRow).getByRole('button', { name: 'Excluir Mercado' }));
  const confirmation = within(screen.getByRole('dialog', { name: 'Excluir despesa' }));
  const cancel = confirmation.getByRole('button', { name: 'Cancelar' });
  expect(cancel).toHaveFocus();
  await user.click(cancel);
  await waitFor(() => expect(within(movedRow).getByRole('button', { name: 'Excluir Mercado' })).toHaveFocus());
  expect(api.delete).not.toHaveBeenCalled();
  expect(movedRow).toBeInTheDocument();

  await user.click(await within(movedRow).findByRole('button', { name: 'Excluir Mercado' }));
  await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Excluir' }));
  await waitFor(() =>
    expect(api.delete).toHaveBeenCalledWith('/api/transaction/manual-expense/7', {
      headers: { 'X-Transaction-Version': 17 },
    }),
  );
  await history.findByText('Nenhum lançamento neste mês.');
  expect(history.getByRole('heading', { name: 'Histórico do mês' })).toHaveFocus();
  expect(screen.getByRole('button', { name: 'Escolher mês e ano' })).toHaveTextContent('mar');
});

it('seleciona a conta recém-criada e envia os centavos digitados como texto decimal', async () => {
  const user = userEvent.setup();
  vi.mocked(api.get).mockImplementation(async (url) => ({
    data: url === '/api/transaction/history/paged' ? historyPage() : [],
  }));
  vi.mocked(api.post).mockImplementation(async (url) => ({
    data: url === '/api/account' ? { id: 3, name: 'Carteira nova' } : undefined,
  }));
  render(
    <MemoryRouter>
      <HistoryPage />
    </MemoryRouter>,
  );

  const emptyForm = await openNewEntry(user);
  expect(emptyForm.getByText('Crie uma conta manual para registrar um lançamento.')).toBeInTheDocument();
  expect(emptyForm.getByRole('button', { name: 'Lançar despesa' })).toBeDisabled();
  await user.keyboard('{Escape}');
  await waitFor(() => expect(screen.getByRole('button', { name: 'Novo lançamento' })).toHaveFocus());

  await user.click(screen.getByRole('button', { name: 'Nova conta' }));
  const account = within(await screen.findByRole('dialog', { name: 'Nova conta manual' }));
  expect(account.getByLabelText('Nome da conta')).toHaveFocus();
  await user.type(account.getByLabelText('Nome da conta'), 'Carteira nova');
  await user.click(account.getByRole('button', { name: 'Criar conta' }));
  await waitFor(() => expect(screen.getByRole('button', { name: 'Nova conta' })).toHaveFocus());

  const form = await openNewEntry(user);
  expect(form.getByRole('combobox', { name: 'Conta' })).toHaveTextContent('Carteira nova');
  await user.type(form.getByLabelText('Descrição'), 'Despesa de teste');
  await user.type(form.getByLabelText('Valor (R$)'), '70368744177664,01');
  fireEvent.change(form.getByLabelText('Data da movimentação'), { target: { value: '2024-03-01' } });
  await user.click(form.getByRole('button', { name: 'Lançar despesa' }));

  await waitFor(() =>
    expect(api.post).toHaveBeenCalledWith(
      '/api/transaction/manual-expense',
      {
        accountId: 3,
        amount: '70368744177664.01',
        description: 'Despesa de teste',
        transactionDate: '2024-03-01',
      },
      { headers: { 'Idempotency-Key': expect.any(String) } },
    ),
  );
});

it('distingue carregamento, falha e histórico vazio, com tentativas independentes', async () => {
  const user = userEvent.setup();
  let finishAccounts!: (value: { data: [] }) => void;
  let failHistory!: (reason: Error) => void;
  const loadingAccounts = new Promise<{ data: [] }>((resolve) => {
    finishAccounts = resolve;
  });
  const loadingHistory = new Promise<{ data: MonthlyHistory }>((_resolve, reject) => {
    failHistory = reject;
  });
  const fetchAccounts = vi.fn().mockReturnValueOnce(loadingAccounts);
  const fetchHistory = vi.fn().mockReturnValueOnce(loadingHistory).mockResolvedValue({ data: historyPage() });
  vi.mocked(api.get).mockImplementation((url) => {
    if (url === '/api/category') return Promise.resolve({ data: [] });
    return url === '/api/account' ? fetchAccounts() : fetchHistory();
  });

  render(
    <MemoryRouter>
      <HistoryPage />
    </MemoryRouter>,
  );
  expect(screen.getByRole('progressbar', { name: 'Carregando contas' })).toBeInTheDocument();
  expect(screen.getByRole('progressbar', { name: 'Carregando histórico' })).toBeInTheDocument();
  expect(screen.queryByText('Nenhum lançamento neste mês.')).not.toBeInTheDocument();
  expect(screen.queryByRole('region', { name: 'Totais do mês' })).not.toBeInTheDocument();

  finishAccounts({ data: [] });
  failHistory(new Error('Falha de teste'));
  const alert = await screen.findByRole('alert');
  expect(alert).toHaveTextContent('Não foi possível carregar o histórico.');
  expect(screen.getByRole('button', { name: 'Nova conta' })).toBeEnabled();
  expect(screen.queryByRole('status')).not.toBeInTheDocument();

  await user.click(within(alert).getByRole('button', { name: 'Tentar novamente' }));
  expect(await screen.findByRole('status')).toHaveTextContent('Nenhum lançamento neste mês.');
  expect(monthlyTotal('Receitas')).toHaveTextContent(/R\$\s*0,00/);
  expect(fetchAccounts).toHaveBeenCalledTimes(1);
  expect(fetchHistory).toHaveBeenCalledTimes(2);
});

it('repete a consulta de contas sem recarregar o histórico', async () => {
  const user = userEvent.setup();
  const fetchAccounts = vi
    .fn()
    .mockRejectedValueOnce(new Error('Falha de teste'))
    .mockResolvedValue({ data: [{ id: 1, name: 'Carteira' }] });
  const entry: AccountTransaction = {
    ...noCategory,
    id: 7,
    accountId: 1,
    accountName: 'Carteira',
    description: 'Despesa fictícia',
    amount: 10,
    amountDecimal: '10.00',
    transactionDate: '2026-10-01',
    type: TransactionType.Expense,
    isManualExpense: true,
    isManualIncome: false,
  };
  const fetchHistory = vi.fn().mockResolvedValue({ data: historyPage([entry]) });
  vi.mocked(api.get).mockImplementation((url) => {
    if (url === '/api/category') return Promise.resolve({ data: [] });
    return url === '/api/account' ? fetchAccounts() : fetchHistory();
  });

  render(
    <MemoryRouter>
      <HistoryPage />
    </MemoryRouter>,
  );
  const alert = await screen.findByRole('alert');
  expect(alert).toHaveTextContent('Não foi possível carregar as contas.');
  expect(screen.getByRole('button', { name: 'Nova conta' })).toBeDisabled();
  expect(await screen.findByRole('button', { name: 'Editar Despesa fictícia' })).toBeDisabled();
  expect(screen.getByRole('button', { name: 'Excluir Despesa fictícia' })).toBeEnabled();

  await user.click(within(alert).getByRole('button', { name: 'Tentar novamente' }));
  await waitFor(() => expect(screen.getByRole('button', { name: 'Nova conta' })).toBeEnabled());
  expect(screen.getByRole('combobox', { name: 'Filtrar por conta' })).not.toHaveAttribute('aria-disabled', 'true');
  expect(fetchAccounts).toHaveBeenCalledTimes(2);
  expect(fetchHistory).toHaveBeenCalledTimes(1);
});

it('preserva a navegação por teclado ao repetir a consulta de categorias', async () => {
  const user = userEvent.setup();
  let finishCategories!: (value: { data: { id: number; name: string }[] }) => void;
  const loadingCategories = new Promise<{ data: { id: number; name: string }[] }>((resolve) => {
    finishCategories = resolve;
  });
  const fetchCategories = vi
    .fn()
    .mockRejectedValueOnce(new Error('Falha inicial'))
    .mockRejectedValueOnce(new Error('Falha na primeira tentativa'))
    .mockReturnValueOnce(loadingCategories);
  const fetchHistory = vi.fn().mockResolvedValue({ data: historyPage() });
  vi.mocked(api.get).mockImplementation((url) => {
    if (url === '/api/category') return fetchCategories();
    if (url === '/api/account') return Promise.resolve({ data: [] });
    return fetchHistory();
  });

  render(
    <MemoryRouter>
      <HistoryPage />
    </MemoryRouter>,
  );
  const alert = await screen.findByRole('alert');
  expect(alert).toHaveTextContent('Não foi possível carregar as categorias.');
  const create = screen.getByRole('button', { name: 'Nova categoria' });
  expect(create).toBeDisabled();
  expect(screen.getByRole('combobox', { name: 'Filtrar por tipo' })).not.toHaveAttribute('aria-disabled', 'true');
  expect(await screen.findByRole('status')).toHaveTextContent('Nenhum lançamento neste mês.');

  const retry = within(alert).getByRole('button', { name: 'Tentar novamente' });
  act(() => retry.focus());
  await user.keyboard('{Enter}');
  const retryAfterFailure = await screen.findByRole('button', { name: 'Tentar novamente' });
  expect(retryAfterFailure).toHaveFocus();

  await user.keyboard('{Enter}');
  expect(screen.getByRole('progressbar', { name: 'Carregando categorias' })).toBeInTheDocument();
  expect(monthlyTotal('Despesas')).toHaveTextContent(/R\$\s*0,00/);
  finishCategories({ data: [{ id: 1, name: 'Compras' }] });
  await waitFor(() => expect(create).toHaveFocus());
  expect(screen.getByRole('combobox', { name: 'Filtrar por categoria' })).not.toHaveAttribute('aria-disabled', 'true');
  expect(fetchHistory).toHaveBeenCalledTimes(1);
});

it.each([
  { viewport: 'desktop', desktop: true, itemRole: 'row' },
  { viewport: 'mobile', desktop: false, itemRole: 'listitem' },
])('preserva filtro, paginação e totais mensais em $viewport', async ({ desktop, itemRole }) => {
  setDesktop(desktop);
  const user = userEvent.setup();
  let failedPageTwo = false;
  const transfer: AccountTransaction = {
    ...noCategory,
    id: 18,
    accountId: 1,
    accountName: 'Carteira',
    destinationAccountId: 2,
    destinationAccountName: 'Reserva',
    description: 'Mover para reserva',
    transactionDate: '2024-03-01',
    amount: 50.01,
    amountDecimal: '50.01',
    type: TransactionType.Transfer,
    isManualIncome: false,
    isManualExpense: false,
    isManualTransfer: true,
  };
  vi.mocked(api.get).mockImplementation(async (url, config) => {
    if (url === '/api/transaction/history/months') return { data: [3, 5] };
    if (url === '/api/category') return { data: [] };
    if (url === '/api/account')
      return {
        data: [
          { id: 1, name: 'Carteira' },
          { id: 2, name: 'Reserva' },
        ],
      };
    const query = config?.params as HistoryQuery | undefined;
    const page = query?.page ?? 1;
    if (desktop && page === 2 && !failedPageTwo) {
      failedPageTwo = true;
      throw new Error('Falha de teste na paginação');
    }
    const item = page === 1 ? { ...transfer, id: 19, description: 'Transferência mais recente' } : transfer;
    return {
      data: {
        ...historyPage([item]),
        page,
        pageSize: 1,
        totalCount: 2,
        incomeDecimal: '500.10',
        netMovementDecimal: '550.11',
      },
    };
  });
  render(
    <MemoryRouter>
      <HistoryPage />
    </MemoryRouter>,
  );
  await chooseHistoryMonth(user, '2024-03');
  if (!desktop) await user.click(screen.getByRole('button', { name: /^Filtros/ }));
  await user.click(await screen.findByRole('combobox', { name: 'Filtrar por conta' }));
  await user.click(screen.getByRole('option', { name: 'Reserva' }));
  await screen.findByRole('button', { name: 'Carregar mais lançamentos' });
  expect(monthlyTotal('Receitas')).toHaveTextContent(/R\$\s*500,10/);
  const nextPage = screen.getByRole('button', { name: 'Carregar mais lançamentos' });
  if (desktop) {
    nextPage.focus();
    await user.keyboard('{Enter}');
    const retry = await screen.findByRole('button', { name: 'Tentar novamente' });
    expect(monthlyTotal('Receitas')).toHaveTextContent(/500,10/);
    await user.click(retry);
  } else {
    await user.pointer({ keys: '[TouchA]', target: nextPage });
  }

  await screen.findByText('Mover para reserva');
  const entries = await screen.findByRole(desktop ? 'table' : 'list', { name: 'Lançamentos do mês' });
  const entry = within(entries)
    .getAllByRole(itemRole)
    .find((item) => item.textContent?.includes('Mover para reserva'));
  expect(entry).toHaveTextContent('Carteira → Reserva');
  expect(entry).toHaveTextContent('Transferência');
  expect(entry).toHaveTextContent('50,01');
  if (desktop) {
    expect(screen.getByRole('button', { name: 'Editar Mover para reserva' })).toBeEnabled();
  } else {
    await user.click(screen.getByRole('button', { name: 'Opções de Mover para reserva' }));
    expect(screen.getByRole('menuitem', { name: 'Editar' })).toBeEnabled();
    await user.keyboard('{Escape}');
  }
  expect(monthlyTotal('Receitas')).toHaveTextContent(/R\$\s*500,10/);
  expect(monthlyTotal('Despesas')).toHaveTextContent(/R\$\s*0,00/);
  expect(monthlyTotal('Movimentação líquida')).toHaveTextContent(/R\$\s*550,11/);
  expect(within(entries).getByText('Transferência mais recente')).toBeVisible();
  expect(screen.queryByRole('button', { name: 'Carregar mais lançamentos' })).not.toBeInTheDocument();
  expect(api.get).toHaveBeenCalledWith(
    '/api/transaction/history/paged',
    expect.objectContaining({ params: { month: '2024-03-01', accountId: 2, page: 2 } }),
  );
});

it('valida contas diferentes e cadastra uma transferência com centavos exatos', async () => {
  const user = userEvent.setup();
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/category') return { data: [] };
    return {
      data:
        url === '/api/account'
          ? [
              { id: 1, name: 'Carteira' },
              { id: 2, name: 'Reserva' },
            ]
          : historyPage(),
    };
  });
  vi.mocked(api.post).mockClear().mockResolvedValue({ data: undefined });
  render(
    <MemoryRouter>
      <HistoryPage />
    </MemoryRouter>,
  );

  const form = await openNewEntry(user);
  await user.click(form.getByRole('button', { name: 'Transferência' }));
  await user.click(form.getByRole('combobox', { name: 'Conta de origem' }));
  await user.click(screen.getByRole('option', { name: 'Carteira' }));
  await user.click(form.getByRole('combobox', { name: 'Conta de destino' }));
  await user.click(screen.getByRole('option', { name: 'Carteira' }));
  await user.type(form.getByLabelText('Descrição'), 'Mover para reserva');
  await user.type(form.getByLabelText('Valor (R$)'), '50,01');
  fireEvent.change(form.getByLabelText('Data da movimentação'), { target: { value: '2024-03-01' } });
  await user.click(form.getByRole('button', { name: 'Lançar transferência' }));
  await form.findByText('Selecione uma conta diferente da origem.');
  expect(api.post).not.toHaveBeenCalled();
  await user.click(form.getByRole('button', { name: 'Despesa' }));
  expect(form.getByLabelText('Valor (R$)')).toHaveValue('50,01');
  await user.click(form.getByRole('button', { name: 'Transferência' }));

  await user.click(form.getByRole('combobox', { name: 'Conta de destino' }));
  await user.click(screen.getByRole('option', { name: 'Reserva' }));
  await user.click(form.getByRole('button', { name: 'Lançar transferência' }));
  await waitFor(() =>
    expect(api.post).toHaveBeenCalledWith(
      '/api/transaction/manual-transfer',
      {
        accountId: 1,
        destinationAccountId: 2,
        description: 'Mover para reserva',
        amount: '50.01',
        transactionDate: '2024-03-01',
      },
      { headers: { 'Idempotency-Key': expect.any(String) } },
    ),
  );
}, 15000);

it('atualiza os totais do Livro-caixa ao criar, editar e excluir uma receita', async () => {
  setDesktop(true);
  const user = userEvent.setup();
  let finishCreation!: () => void;
  let income: AccountTransaction | undefined;
  const recordIncome = (payload: ManualTransactionRequest) => {
    const { amount, ...fields } = payload;
    income = {
      ...noCategory,
      ...fields,
      id: 9,
      accountName: 'Carteira',
      amount: Number(amount),
      amountDecimal: amount,
      type: TransactionType.Income,
      isManualExpense: false,
      isManualIncome: true,
    };
    return { data: income };
  };
  vi.mocked(api.get).mockImplementation(async (url, config) => {
    if (url === '/api/transaction/history/months') return { data: [] };
    if (url === '/api/category') return { data: [] };
    if (url === '/api/account') return { data: [{ id: 1, name: 'Carteira' }] };
    const query = config?.params as HistoryQuery | undefined;
    const item = income && query?.month === income.transactionDate.slice(0, 7) + '-01' ? income : undefined;
    return {
      data: {
        ...historyPage(item ? [item] : []),
        incomeDecimal: item?.amountDecimal ?? '0.00',
        netMovementDecimal: item?.amountDecimal ?? '0.00',
      },
    };
  });
  vi.mocked(api.post)
    .mockRejectedValueOnce(new Error('Falha de teste'))
    .mockImplementation(async (_url, payload) => {
      // A resposta fica sob controle do cenário para verificar a tentativa em andamento.
      await new Promise<void>((resolve) => {
        finishCreation = resolve;
      });
      return recordIncome(payload as ManualTransactionRequest);
    });
  vi.mocked(api.put).mockImplementation(async (_url, payload) => recordIncome(payload as ManualTransactionRequest));
  vi.mocked(api.delete).mockImplementation(async () => {
    income = undefined;
    return { data: undefined };
  });

  render(
    <MemoryRouter initialEntries={['/history?mes=2024-09']}>
      <App />
    </MemoryRouter>,
  );
  await screen.findByRole('heading', { name: 'Livro-caixa' });
  const navigation = within(screen.getByRole('navigation', { name: 'Navegação principal' }));
  expect(navigation.getByRole('link', { name: 'Livro-caixa' })).toHaveAttribute('aria-current', 'page');
  expect(navigation.queryByRole('link', { name: 'Pessoas' })).not.toBeInTheDocument();

  const form = await openNewEntry(user);
  await user.click(form.getByRole('button', { name: 'Receita' }));
  await user.click(form.getByRole('combobox', { name: 'Conta' }));
  await user.click(await screen.findByRole('option', { name: 'Carteira' }));
  await user.type(form.getByLabelText('Descrição'), 'Salário de teste');
  await user.type(form.getByLabelText('Valor (R$)'), '125,40');
  fireEvent.change(form.getByLabelText('Data da movimentação'), { target: { value: '2024-10-31' } });
  await user.click(form.getByRole('button', { name: 'Lançar receita' }));
  await form.findByText('Não foi possível salvar o lançamento. Tente novamente.');
  expect(form.getByLabelText('Valor (R$)')).toHaveValue('125,40');
  await user.click(form.getByRole('button', { name: 'Tentar de novo' }));

  expect(await form.findByRole('button', { name: 'Salvando…' })).toBeDisabled();
  expect(form.getByLabelText('Valor (R$)')).toHaveValue('125,40');
  await act(async () => finishCreation());
  await waitFor(() => expect(screen.queryByRole('dialog', { name: 'Novo lançamento' })).not.toBeInTheDocument());
  const entries = within(await screen.findByRole('table', { name: 'Lançamentos do mês' }));
  const editButton = entries.getByRole('button', { name: 'Editar Salário de teste' });
  const attempts = vi.mocked(api.post).mock.calls.filter(([url]) => url === '/api/transaction/manual-income');
  expect(attempts).toHaveLength(2);
  expect(attempts[0][2]).toEqual(attempts[1][2]);
  expect(api.post).toHaveBeenCalledWith(
    '/api/transaction/manual-income',
    {
      accountId: 1,
      description: 'Salário de teste',
      transactionDate: '2024-10-31',
      amount: '125.40',
    },
    { headers: { 'Idempotency-Key': expect.any(String) } },
  );
  expect(monthlyTotal('Receitas')).toHaveTextContent(/R\$\s*125,40/);
  expect(monthlyTotal('Despesas')).toHaveTextContent(/R\$\s*0,00/);

  await user.click(editButton);
  const edit = within(screen.getByRole('form', { name: 'Editar receita' }));
  expect(edit.getByLabelText('Valor (R$)')).toHaveValue('125,40');
  await user.clear(edit.getByLabelText('Valor (R$)'));
  await user.type(edit.getByLabelText('Valor (R$)'), '200,10');
  fireEvent.change(edit.getByLabelText('Data da movimentação'), { target: { value: '2024-11-01' } });
  await user.click(edit.getByRole('button', { name: 'Salvar alterações' }));
  await screen.findByText('Nenhum lançamento neste mês.');
  expect(api.put).toHaveBeenCalledWith(
    '/api/transaction/manual-income/9',
    {
      accountId: 1,
      description: 'Salário de teste',
      transactionDate: '2024-11-01',
      amount: '200.10',
    },
    { headers: { 'X-Transaction-Version': 17 } },
  );
  expect(monthlyTotal('Receitas')).toHaveTextContent(/R\$\s*0,00/);

  await chooseHistoryMonth(user, '2024-11');
  const deleteButton = await screen.findByRole('button', { name: 'Excluir Salário de teste' });
  expect(monthlyTotal('Movimentação líquida')).toHaveTextContent(/R\$\s*200,10/);
  await user.click(deleteButton);
  await user.click(
    within(screen.getByRole('dialog', { name: 'Excluir receita' })).getByRole('button', { name: 'Excluir' }),
  );
  await screen.findByText('Nenhum lançamento neste mês.');
  expect(api.delete).toHaveBeenCalledWith('/api/transaction/manual-income/9', {
    headers: { 'X-Transaction-Version': 17 },
  });
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  expect(monthlyTotal('Movimentação líquida')).toHaveTextContent(/R\$\s*0,00/);
}, 20000);

it.each([
  { viewport: 'desktop', desktop: true, entriesRole: 'table' },
  { viewport: 'mobile', desktop: false, entriesRole: 'list' },
])(
  'cria, atribui, troca e limpa categorias com filtros ativos em $viewport',
  async ({ desktop, entriesRole }) => {
    setDesktop(desktop);
    const user = userEvent.setup();
    let entry: AccountTransaction = {
      ...noCategory,
      id: 27,
      accountId: 1,
      accountName: 'Carteira',
      description: 'Mercado importado',
      transactionDate: '2024-05-03',
      amount: 38.09,
      amountDecimal: '38.09',
      type: TransactionType.Expense,
      isManualIncome: false,
      isManualExpense: false,
    };
    const initialCategory = { id: 2, name: 'Compras' };
    const newCategory = { id: 3, name: 'Mercado' };
    vi.mocked(api.get).mockImplementation(async (url, config) => {
      if (url === '/api/transaction/history/months') return { data: [3, 5] };
      if (url === '/api/category') return { data: [initialCategory, { id: 4, name: 'Sem categoria' }] };
      if (url === '/api/account') return { data: [{ id: 1, name: 'Carteira' }] };
      const query = config?.params as Pick<HistoryQuery, 'month' | 'accountId'> & {
        type?: TransactionType;
        categoryId?: number;
        uncategorized?: boolean;
      };
      const matchesCategory = query.uncategorized
        ? entry.categoryId === null
        : query.categoryId === undefined || entry.categoryId === query.categoryId;
      const matches =
        query.month === '2024-05-01' &&
        (query.type === undefined || query.type === entry.type) &&
        (query.accountId === null || query.accountId === entry.accountId) &&
        matchesCategory;
      return {
        data: {
          ...historyPage(matches ? [entry] : []),
          expenseDecimal: matches ? '38.09' : '0.00',
        },
      };
    });
    vi.mocked(api.post).mockResolvedValue({ data: newCategory });
    vi.mocked(api.put).mockImplementation(async (_url, payload) => {
      const { categoryId } = payload as { categoryId: number | null };
      entry = {
        ...entry,
        categoryId,
        categoryName: [initialCategory, newCategory].find((category) => category.id === categoryId)?.name ?? null,
        categoryManuallySet: true,
      };
      return { data: undefined };
    });

    render(
      <MemoryRouter initialEntries={['/history?mes=2024-05']}>
        <HistoryPage />
      </MemoryRouter>,
    );
    if (!desktop) await user.click(screen.getByRole('button', { name: 'Ações' }));
    const create = screen.getByRole('button', { name: 'Nova categoria' });
    await waitFor(() => expect(create).toBeEnabled());
    await user.click(create);
    const createForm = within(screen.getByRole('form', { name: 'Nova categoria' }));
    await user.type(createForm.getByLabelText('Nome da categoria'), ' Mercado ');
    await user.click(createForm.getByRole('button', { name: 'Criar categoria' }));
    await waitFor(() => expect(api.post).toHaveBeenCalledWith('/api/category', { name: 'Mercado' }));
    await waitFor(() => expect(create).toHaveFocus());

    async function select(label: string, option: string) {
      await user.click(screen.getByRole('combobox', { name: label }));
      await user.click(await screen.findByRole('option', { name: option }));
    }

    async function classify(from: string, to: string) {
      const entries = await screen.findByRole(entriesRole, { name: 'Lançamentos do mês' });
      const button = within(entries).getByRole('button', { name: from + ' · Classificar Mercado importado' });
      if (desktop) {
        act(() => button.focus());
        await user.keyboard('{Enter}');
      } else {
        await user.pointer({ keys: '[TouchA]', target: button });
      }
      expect(screen.getByRole('combobox', { name: 'Categoria' })).toHaveTextContent(from);
      await select('Categoria', to);
      await user.click(screen.getByRole('button', { name: 'Salvar categoria' }));
    }

    if (!desktop) await user.click(screen.getByRole('button', { name: /^Filtros/ }));
    await select('Filtrar por conta', 'Carteira');
    await select('Filtrar por tipo', 'Despesa');
    await select('Filtrar por categoria', 'Sem categoria');
    await classify('Sem categoria', 'Categoria · Mercado');
    expect(api.put).toHaveBeenCalledWith(
      '/api/transaction/27/category',
      { categoryId: 3 },
      { headers: { 'X-Transaction-Version': 17 } },
    );
    await screen.findByText('Nenhum lançamento com estes filtros.');
    expect(monthlyTotal('Despesas')).toHaveTextContent(/R\$\s*0,00/);
    expect(screen.getByRole('heading', { name: 'Histórico do mês' })).toHaveFocus();

    await select('Filtrar por categoria', 'Categoria · Mercado');
    await classify('Categoria · Mercado', 'Categoria · Compras');
    expect(api.put).toHaveBeenCalledWith(
      '/api/transaction/27/category',
      { categoryId: 2 },
      { headers: { 'X-Transaction-Version': 17 } },
    );
    await screen.findByText('Nenhum lançamento com estes filtros.');
    expect(api.get).toHaveBeenLastCalledWith(
      '/api/transaction/history/paged',
      expect.objectContaining({ params: { month: '2024-05-01', accountId: 1, type: 0, categoryId: 3, page: 1 } }),
    );

    await select('Filtrar por categoria', 'Categoria · Compras');
    await classify('Categoria · Compras', 'Sem categoria');
    expect(api.put).toHaveBeenLastCalledWith(
      '/api/transaction/27/category',
      { categoryId: null },
      { headers: { 'X-Transaction-Version': 17 } },
    );
    await screen.findByText('Nenhum lançamento com estes filtros.');
    await select('Filtrar por categoria', 'Sem categoria');
    await screen.findByRole('button', { name: 'Sem categoria · Classificar Mercado importado' });
    expect(api.get).toHaveBeenLastCalledWith(
      '/api/transaction/history/paged',
      expect.objectContaining({ params: { month: '2024-05-01', accountId: 1, type: 0, uncategorized: true, page: 1 } }),
    );
    expect(monthlyTotal('Despesas')).toHaveTextContent(/R\$\s*38,09/);
  },
  45000,
);

it('risca e restaura o mesmo lançamento importado pelo histórico', async () => {
  setDesktop(true);
  const entry: AccountTransaction = {
    ...noCategory,
    id: 84,
    accountId: 1,
    accountName: 'Conta de teste',
    description: 'Compra do teste',
    transactionDate: '2026-10-10',
    amount: 35,
    amountDecimal: '35.00',
    type: TransactionType.Expense,
    isManualExpense: false,
    isManualIncome: false,
    isImported: true,
  };
  let stricken = false;
  vi.mocked(api.get).mockImplementation(async (url, config) => ({
    data:
      url === '/api/transaction/history/paged'
        ? historyPage(
            Boolean((config?.params as { stricken?: boolean } | undefined)?.stricken) === stricken
              ? [{ ...entry, isStricken: stricken }]
              : [],
          )
        : [],
  }));
  vi.mocked(api.put).mockImplementation(async (_url, data) => {
    stricken = (data as { isStricken: boolean }).isStricken;
    return { data: null };
  });
  const user = userEvent.setup();
  render(
    <MemoryRouter initialEntries={['/history?mes=2026-10']}>
      <HistoryPage />
    </MemoryRouter>,
  );
  await user.click(await screen.findByRole('button', { name: 'Riscar Compra do teste' }));
  await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Riscar' }));
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  await user.click(screen.getByRole('button', { name: 'Lançamentos riscados' }));
  await user.click(await screen.findByRole('button', { name: 'Restaurar Compra do teste' }));
  await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Restaurar' }));
  expect(api.put).toHaveBeenLastCalledWith(
    '/api/transaction/84/stricken',
    { isStricken: false },
    { headers: { 'X-Transaction-Version': 17 } },
  );
});
