import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, it, vi } from 'vitest';

import { api } from '../services/api';
import type { AccountTransaction, ManualExpenseRequest } from '../types/history';
import { TransactionType } from '../types/transaction';
import { HistoryPage } from './HistoryPage';

vi.mock('../services/api', () => ({
  api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() },
}));

it('preserva os centavos ao mover uma despesa para outro mês e atualiza o histórico após excluir', async () => {
  const user = userEvent.setup();
  const largeAmount = '70368744177664.01';
  let expense: AccountTransaction | undefined = {
    id: 7,
    accountId: 1,
    accountName: 'Carteira',
    description: 'Mercado',
    transactionDate: '2024-02-29',
    amount: Number(largeAmount),
    amountDecimal: largeAmount,
    type: TransactionType.Expense,
    isManualExpense: true,
  };

  vi.mocked(api.get).mockImplementation(async (url, config) => ({
    data:
      url === '/api/account'
        ? [{ id: 1, name: 'Carteira' }]
        : expense && config?.params.month === `${expense.transactionDate.slice(0, 7)}-01`
          ? [expense]
          : [],
  }));
  vi.mocked(api.put).mockImplementation(async (_url, payload) => {
    if (!expense) throw new Error('Despesa de teste ausente.');
    const { amount, ...fields } = payload as ManualExpenseRequest;
    expense = { ...expense, ...fields, amount: Number(amount), amountDecimal: amount };
    return { data: expense };
  });
  vi.mocked(api.delete).mockImplementation(async () => {
    expense = undefined;
    return { data: undefined };
  });

  render(<HistoryPage />);
  const month = screen.getByLabelText('Mês');
  const history = within(screen.getByRole('region', { name: 'Histórico do mês' }));
  fireEvent.change(month, { target: { value: '2024-02' } });

  const initialRow = await history.findByRole('row', { name: /29\/02\/2024.*Mercado/ });
  expect(initialRow).toHaveTextContent('70.368.744.177.664,01');
  await user.click(within(initialRow).getByRole('button', { name: 'Editar Mercado' }));
  const edit = within(screen.getByRole('form', { name: 'Editar despesa' }));
  expect(edit.getByLabelText('Valor (R$)')).toHaveValue('70368744177664,01');
  fireEvent.change(edit.getByLabelText('Data da movimentação'), { target: { value: '2024-03-01' } });
  await user.click(edit.getByRole('button', { name: 'Salvar alterações' }));

  await waitFor(() =>
    expect(api.put).toHaveBeenCalledWith('/api/transaction/manual-expense/7', {
      accountId: 1,
      description: 'Mercado',
      transactionDate: '2024-03-01',
      amount: largeAmount,
    }),
  );
  await history.findByText('Nenhum lançamento neste mês.');
  expect(month).toHaveValue('2024-02');
  fireEvent.change(month, { target: { value: '2024-03' } });
  const movedRow = await history.findByRole('row', { name: /01\/03\/2024.*Mercado/ });
  expect(movedRow).toHaveTextContent('70.368.744.177.664,01');

  await user.click(within(movedRow).getByRole('button', { name: 'Excluir Mercado' }));
  const confirmation = within(screen.getByRole('dialog'));
  await user.click(confirmation.getByRole('button', { name: 'Cancelar' }));
  expect(api.delete).not.toHaveBeenCalled();
  expect(movedRow).toBeInTheDocument();

  await user.click(await within(movedRow).findByRole('button', { name: 'Excluir Mercado' }));
  await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Confirmar' }));
  await waitFor(() => expect(api.delete).toHaveBeenCalledWith('/api/transaction/manual-expense/7'));
  await history.findByText('Nenhum lançamento neste mês.');
  expect(month).toHaveValue('2024-03');
});

it('seleciona a conta recém-criada e envia os centavos digitados como texto decimal', async () => {
  const user = userEvent.setup();
  vi.mocked(api.get).mockResolvedValue({ data: [] });
  vi.mocked(api.post).mockImplementation(async (url) => ({
    data: url === '/api/account' ? { id: 3, name: 'Carteira nova' } : undefined,
  }));
  render(<HistoryPage />);

  await user.type(screen.getByLabelText('Nome da conta'), 'Carteira nova');
  await user.click(screen.getByRole('button', { name: 'Criar conta' }));
  await waitFor(() => expect(screen.getByRole('combobox', { name: 'Conta' })).toHaveTextContent('Carteira nova'));

  await user.type(screen.getByLabelText('Descrição'), 'Despesa de teste');
  await user.type(screen.getByLabelText('Valor (R$)'), '70368744177664,01');
  fireEvent.change(screen.getByLabelText('Data da movimentação'), { target: { value: '2024-03-01' } });
  await user.click(screen.getByRole('button', { name: 'Lançar despesa' }));

  await waitFor(() =>
    expect(api.post).toHaveBeenCalledWith('/api/transaction/manual-expense', {
      accountId: 3,
      amount: '70368744177664.01',
      description: 'Despesa de teste',
      transactionDate: '2024-03-01',
    }),
  );
});
