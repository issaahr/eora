import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeAll, beforeEach, expect, it, vi } from 'vitest';

import { App } from '../App';
import { api } from '../services/api';
import type { CreateCategoryLimitRequest, UpdateCategoryLimitRequest } from '../types/categoryLimit';

vi.mock('../services/api', () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));
vi.mock('../services/sessionService', () => ({
  sessionService: {
    get: async () => ({ username: 'titular fictício', expiresAt: new Date(Date.now() + 600_000).toISOString() }),
  },
}));

beforeAll(async () => {
  // Prepare a rota antes das esperas que verificam a interação com os limites.
  await import('./CategoryLimitsPage');
});

function renderLimits() {
  render(
    <MemoryRouter initialEntries={['/limits?month=2026-10']}>
      <App />
    </MemoryRouter>,
  );
}

beforeEach(() => vi.resetAllMocks());

it.each([
  { desktop: true, role: 'table' },
  { desktop: false, role: 'list' },
])(
  'mantém o teto entre meses e permite criar, editar e excluir em $role',
  async ({ desktop, role }) => {
    const user = userEvent.setup();
    vi.stubGlobal(
      'matchMedia',
      vi.fn((media: string) => ({
        media,
        matches: desktop && media.includes('min-width'),
        addEventListener: vi.fn(),
        removeEventListener: vi.fn(),
      })),
    );
    let amount: string | undefined;
    let pendingReload: Promise<void> | undefined;
    let finishReload!: () => void;
    vi.mocked(api.get).mockImplementation(async (url, config) => {
      if (url === '/api/category') return { data: [{ id: 2, name: 'Mercado' }] };
      const month = (config?.params as { month: string } | undefined)?.month;
      await pendingReload;
      const october = month === '2026-10-01';
      const items = amount
        ? [
            {
              categoryId: 2,
              categoryName: 'Mercado',
              amountDecimal: amount,
              spentDecimal: october ? '52.31' : '0.00',
              remainingDecimal: '0.00',
              exceededDecimal: '0.00',
              version: 'a6bafb84-03ab-4bf6-9415-2adece04a091',
            },
          ]
        : [];
      return { data: { month, items } };
    });
    vi.mocked(api.post).mockImplementation(async (_url, request) => {
      amount = (request as CreateCategoryLimitRequest).amount;
      return { data: null };
    });
    vi.mocked(api.put).mockImplementation(async (_url, request) => {
      amount = (request as UpdateCategoryLimitRequest).amount;
      return { data: null };
    });
    vi.mocked(api.delete).mockImplementation(async () => {
      amount = undefined;
      pendingReload = new Promise<void>((resolve) => {
        finishReload = resolve;
      });
      return { data: null };
    });

    try {
      renderLimits();
      expect(await screen.findByText('Nenhum teto mensal cadastrado.')).toBeVisible();
      const create = screen.getByRole('button', { name: 'Novo limite' });
      await waitFor(() => expect(create).toBeEnabled());
      await user.click(create);
      const form = within(await screen.findByRole(desktop ? 'region' : 'dialog', { name: 'Novo limite' }));
      await user.click(form.getByRole('combobox', { name: 'Categoria' }));
      await user.click(await screen.findByRole('option', { name: 'Mercado' }));
      fireEvent.change(form.getByRole('textbox', { name: 'Teto mensal (R$)' }), {
        target: { value: '70368744177664,01' },
      });
      await user.click(form.getByRole('button', { name: 'Salvar limite' }));

      const october = await screen.findByRole(role, { name: 'Limites por categoria' });
      expect(october).toHaveTextContent(/70\.368\.744\.177\.664,01/);
      expect(october).toHaveTextContent(/52,31/);
      expect(api.post).toHaveBeenCalledWith('/api/category-limits', { categoryId: 2, amount: '70368744177664.01' });

      await user.click(screen.getByRole('button', { name: 'novembro de 2026' }));
      const november = await screen.findByRole(role, { name: 'Limites por categoria' });
      expect(november).toHaveTextContent(/70\.368\.744\.177\.664,01/);
      expect(november).not.toHaveTextContent(/52,31/);
      expect(api.get).toHaveBeenCalledWith(
        '/api/category-limits/usage',
        expect.objectContaining({ params: { month: '2026-11-01' } }),
      );

      await user.click(within(november).getByRole('button', { name: 'Editar limite de Mercado' }));
      const edit = within(await screen.findByRole(desktop ? 'region' : 'dialog', { name: 'Editar limite' }));
      const input = edit.getByRole('textbox', { name: 'Teto mensal (R$)' });
      expect(input).toHaveValue('70368744177664,01');
      fireEvent.change(input, { target: { value: '55,10' } });
      await user.click(edit.getByRole('button', { name: 'Salvar limite' }));
      expect(await screen.findByText(/55,10/)).toBeVisible();
      expect(api.put).toHaveBeenCalledWith(
        '/api/category-limits/2',
        { amount: '55.10' },
        {
          headers: { 'X-Category-Limit-Version': 'a6bafb84-03ab-4bf6-9415-2adece04a091' },
        },
      );

      await user.click(screen.getByRole('button', { name: 'Excluir limite de Mercado' }));
      let confirmation = within(await screen.findByRole('dialog'));
      expect(confirmation.getByText(/A exclusão vale para todos os meses/)).toBeVisible();
      await user.click(confirmation.getByRole('button', { name: 'Cancelar' }));
      expect(api.delete).not.toHaveBeenCalled();
      await user.click(screen.getByRole('button', { name: 'Excluir limite de Mercado' }));
      confirmation = within(await screen.findByRole('dialog'));
      await user.click(confirmation.getByRole('button', { name: 'Excluir limite' }));
      expect(await screen.findByText('Carregando limites do mês…')).toBeVisible();
      expect(screen.getByRole('heading', { name: 'Limites de novembro de 2026' })).toHaveFocus();
      await user.tab();
      const previousMonth = screen.getByRole('button', { name: 'outubro de 2026' });
      expect(previousMonth).toHaveFocus();
      finishReload();
      expect(await screen.findByText('Nenhum teto mensal cadastrado.')).toBeVisible();
      expect(api.delete).toHaveBeenCalledWith('/api/category-limits/2', {
        headers: { 'X-Category-Limit-Version': 'a6bafb84-03ab-4bf6-9415-2adece04a091' },
      });
      expect(previousMonth).toHaveFocus();
    } finally {
      vi.unstubAllGlobals();
    }
  },
  15000,
);

it('recupera a consulta de limites após um erro sem perder o mês', async () => {
  let failUsage = true;
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/category') return { data: [] };
    if (failUsage) throw new Error('falha fictícia');
    return { data: { month: '2026-10-01', items: [] } };
  });

  renderLimits();
  expect(await screen.findByRole('alert')).toHaveTextContent('Não foi possível carregar os limites do mês.');
  failUsage = false;
  await userEvent.click(screen.getByRole('button', { name: 'Tentar novamente' }));
  expect(screen.getByRole('heading', { name: /^Limites de/ })).toHaveFocus();
  expect(await screen.findByText('Nenhum teto mensal cadastrado.')).toBeVisible();
  expect(screen.getByRole('heading', { name: 'Limites de outubro de 2026' })).toBeVisible();
  expect(screen.getByRole('button', { name: 'Novo limite' })).toBeDisabled();
});

it('mostra o teto criado em outra sessão ao fechar o formulário após um conflito', async () => {
  const user = userEvent.setup();
  const limit = {
    categoryId: 2,
    categoryName: 'Mercado',
    amountDecimal: '75.10',
    spentDecimal: '15.00',
    remainingDecimal: '60.10',
    exceededDecimal: '0.00',
    version: 'a6bafb84-03ab-4bf6-9415-2adece04a091',
  };
  let createdElsewhere = false;
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/category')
      return {
        data: [
          { id: 2, name: 'Mercado' },
          { id: 3, name: 'Transporte' },
        ],
      };
    return { data: { month: '2026-10-01', items: createdElsewhere ? [limit] : [] } };
  });
  vi.mocked(api.post).mockImplementationOnce(async () => {
    createdElsewhere = true;
    throw { isAxiosError: true, response: { status: 409 } };
  });
  renderLimits();

  const open = await screen.findByRole('button', { name: 'Novo limite' });
  await waitFor(() => expect(open).toBeEnabled());
  await user.click(open);
  const dialog = within(await screen.findByRole('dialog'));
  await user.click(dialog.getByRole('combobox', { name: 'Categoria' }));
  await user.click(await screen.findByRole('option', { name: 'Mercado' }));
  const amount = dialog.getByRole('textbox', { name: 'Teto mensal (R$)' });
  fireEvent.change(amount, { target: { value: '60,05' } });
  await user.click(dialog.getByRole('button', { name: 'Salvar limite' }));
  expect(await dialog.findByRole('alert')).toHaveTextContent('Esta categoria já tem um teto mensal.');
  expect(amount).toHaveValue('60,05');
  await user.click(dialog.getByRole('button', { name: 'Cancelar' }));

  expect(await screen.findByText(/75,10/)).toBeVisible();
  await user.click(screen.getByRole('button', { name: 'Novo limite' }));
  const refreshed = within(await screen.findByRole('dialog'));
  await user.click(refreshed.getByRole('combobox', { name: 'Categoria' }));
  expect(await screen.findByRole('option', { name: 'Transporte' })).toBeVisible();
  expect(screen.queryByRole('option', { name: 'Mercado' })).not.toBeInTheDocument();
}, 15000);
