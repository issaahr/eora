import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeAll, beforeEach, expect, it, vi } from 'vitest';

import { App } from '../App';
import { api } from '../services/api';
import type { SavingsContribution, SavingsGoal } from '../types/savingsGoal';

vi.mock('../services/api', () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn() } }));
vi.mock('../services/sessionService', () => ({
  sessionService: {
    get: async () => ({ username: 'titular fictício', expiresAt: new Date(Date.now() + 600_000).toISOString() }),
  },
}));

beforeAll(async () => {
  // A compilação inicial da rota fica fora das esperas dos formulários.
  await import('./SavingsGoalsPage');
});

beforeEach(() => vi.resetAllMocks());

it('repete a criação de meta com a mesma chave quando a resposta falha', async () => {
  const user = userEvent.setup();
  vi.mocked(api.get).mockResolvedValue({ data: [] });
  vi.mocked(api.post).mockRejectedValueOnce(new Error('Resposta perdida')).mockResolvedValueOnce({ data: null });
  render(
    <MemoryRouter initialEntries={['/goals']}>
      <App />
    </MemoryRouter>,
  );

  await user.click(await screen.findByRole('button', { name: 'Nova meta' }));
  const form = within(await screen.findByRole('dialog'));
  await user.type(form.getByLabelText('Nome'), 'Viagem');
  await user.type(form.getByLabelText('Valor-alvo (R$)'), '1200,00');
  fireEvent.change(form.getByLabelText('Prazo'), { target: { value: '2099-12-01' } });
  await user.click(form.getByRole('button', { name: 'Salvar meta' }));
  expect(await form.findByText('Não foi possível salvar a meta. Tente novamente.')).toBeVisible();
  await user.click(form.getByRole('button', { name: 'Salvar meta' }));

  expect(await screen.findByText('Meta salva.')).toBeVisible();
  expect(api.post).toHaveBeenCalledTimes(2);
  expect(vi.mocked(api.post).mock.calls[0]).toEqual(vi.mocked(api.post).mock.calls[1]);
  expect(api.post).toHaveBeenCalledWith(
    '/api/savings-goals',
    { name: 'Viagem', targetAmount: '1200.00', targetDate: '2099-12-01' },
    { headers: { 'Idempotency-Key': expect.stringMatching(/^[\da-f-]{36}$/) } },
  );
});

it('abre Metas pela navegação e registra um aporte vinculado com centavos', async () => {
  const user = userEvent.setup();
  const goal: SavingsGoal = {
    id: 18,
    name: 'Viagem',
    targetAmountDecimal: '1200.00',
    targetDate: '2027-02-28',
    reservedAmountDecimal: '0.00',
    remainingAmountDecimal: '1200.00',
    progressPercent: 0,
    monthlyAmountDecimal: '400.00',
    status: 'Active',
    version: 'goal-version',
  };
  const transfer = {
    id: 42,
    date: '2026-12-01',
    description: 'Para a reserva',
    amountDecimal: '500.00',
    sourceAccountName: 'Conta corrente',
    destinationAccountName: 'Reserva de viagem',
  };
  const otherTransfer = { ...transfer, id: 43, destinationAccountName: 'Reserva de emergência' };
  let contribution: SavingsContribution | undefined;
  vi.mocked(api.get).mockImplementation(async (url) => {
    if (url === '/api/savings-goals') return { data: [goal] };
    if (url === '/api/savings-goals/18/contributions') return { data: contribution ? [contribution] : [] };
    if (url === '/api/savings-goals/available-transfers')
      return { data: { items: [otherTransfer, transfer], hasNext: false } };
    throw new Error('Caminho inesperado');
  });
  vi.mocked(api.put).mockImplementation(async (url) => {
    if (url.endsWith('/cancellation') && contribution) {
      contribution = { ...contribution, transfer: null, cancelledAt: '2026-12-01T17:00:00Z' };
      goal.reservedAmountDecimal = '0.00';
      goal.remainingAmountDecimal = '1200.00';
      goal.progressPercent = 0;
      goal.monthlyAmountDecimal = '400.00';
      return { data: null };
    }
    contribution = {
      id: url.slice(url.lastIndexOf('/') + 1),
      transfer,
      amountDecimal: '300.01',
      version: 'contribution-version',
      cancelledAt: null,
    };
    goal.reservedAmountDecimal = '300.01';
    goal.remainingAmountDecimal = '899.99';
    goal.progressPercent = 25;
    goal.monthlyAmountDecimal = '300.00';
    return { data: contribution };
  });

  render(
    <MemoryRouter initialEntries={['/limits']}>
      <App />
    </MemoryRouter>,
  );
  const navigation = await screen.findByRole('navigation', { name: 'Navegação principal' });
  await user.click(within(navigation).getByRole('link', { name: 'Metas' }));
  expect(await screen.findByRole('heading', { name: 'Viagem' })).toBeVisible();
  await user.click(screen.getByRole('button', { name: 'Ver aportes' }));
  expect(await screen.findByText('Nenhum aporte registrado.')).toBeVisible();
  await user.click(screen.getByRole('button', { name: 'Novo aporte' }));
  const form = within(await screen.findByRole('dialog'));
  fireEvent.change(form.getByRole('textbox', { name: 'Valor do aporte (R$)' }), { target: { value: '300,01' } });
  await user.click(form.getByRole('button', { name: 'Vincular transferência' }));
  expect(await form.findByRole('button', { name: /Reserva de emergência.*#43/ })).toBeVisible();
  await user.click(form.getByRole('button', { name: /Conta corrente → Reserva de viagem.*#42/ }));
  await user.click(form.getByRole('button', { name: 'Salvar aporte' }));

  expect(await screen.findByText('Aporte salvo.')).toBeVisible();
  expect(await screen.findByText(/899,99 restantes/)).toBeVisible();
  expect(await screen.findByText(/Transferência vinculada: Para a reserva.*Reserva de viagem.*#42/)).toBeVisible();
  expect(api.put).toHaveBeenCalledWith(
    expect.stringMatching(/^\/api\/savings-goals\/18\/contributions\/[\da-f-]+$/),
    { amount: '300.01', transferId: 42 },
    undefined,
  );
  await user.click(screen.getByRole('button', { name: 'Corrigir aporte' }));
  await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Salvar aporte' }));
  await waitFor(() => expect(screen.getByRole('heading', { name: 'Aportes · Viagem' })).toHaveFocus());
  const cancelContribution = screen.getByRole('button', { name: 'Cancelar aporte' });
  await user.click(cancelContribution);
  await user.keyboard('{Escape}');
  expect(cancelContribution).toHaveFocus();
  await user.keyboard('{Enter}');
  const confirmation = within(await screen.findByRole('dialog'));
  await user.tab();
  expect(confirmation.getByRole('button', { name: 'Confirmar cancelamento' })).toHaveFocus();
  await user.keyboard('{Enter}');
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  expect(screen.getByRole('heading', { name: 'Aportes · Viagem' })).toHaveFocus();
  expect(await screen.findByText('Aporte cancelado.')).toBeVisible();
  expect(await screen.findByText(/1\.200,00 restantes/)).toBeVisible();
  expect(await screen.findByText('Cancelado', { exact: true })).toBeVisible();
  expect(api.put).toHaveBeenLastCalledWith(
    expect.stringMatching(/\/contributions\/[\da-f-]+\/cancellation$/),
    undefined,
    { headers: { 'X-Savings-Goal-Version': 'contribution-version' } },
  );
});
