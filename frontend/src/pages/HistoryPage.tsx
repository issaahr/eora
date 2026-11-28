import { zodResolver } from '@hookform/resolvers/zod';
import {
  Alert,
  Button,
  CircularProgress,
  MenuItem,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material';
import { useRef, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import type { z } from 'zod';

import { ConfirmDialog } from '../components/common/ConfirmDialog';
import { useHistory } from '../hooks/useHistory';
import { manualAccountSchema, manualExpenseSchema } from '../schemas/manualEntrySchema';
import type { AccountTransaction } from '../services/historyService';
import { formatCurrency } from '../utils/currency';

export function HistoryPage() {
  const history = useHistory();
  const [accountError, setAccountError] = useState(false);
  const [expenseError, setExpenseError] = useState(false);
  const [editingExpenseId, setEditingExpenseId] = useState<number | null>(null);
  const [pendingDelete, setPendingDelete] = useState<AccountTransaction | null>(null);
  const [isDeleting, setIsDeleting] = useState(false);
  const [deleteError, setDeleteError] = useState(false);
  const expenseHeading = useRef<HTMLHeadingElement>(null);
  const isEditing = editingExpenseId !== null;
  const accountForm = useForm({
    resolver: zodResolver(manualAccountSchema),
    defaultValues: { name: '' },
  });
  const expenseForm = useForm<z.input<typeof manualExpenseSchema>, unknown, z.output<typeof manualExpenseSchema>>({
    resolver: zodResolver(manualExpenseSchema),
    defaultValues: { accountId: '', description: '', amount: '', transactionDate: history.today },
  });
  const accountErrors = accountForm.formState.errors;
  const expenseErrors = expenseForm.formState.errors;

  const submitAccount = accountForm.handleSubmit(async ({ name }) => {
    setAccountError(false);
    try {
      const account = await history.createAccount(name);
      accountForm.reset();
      if (!isEditing) expenseForm.setValue('accountId', String(account.id), { shouldValidate: true });
    } catch {
      setAccountError(true);
    }
  });

  const submitExpense = expenseForm.handleSubmit(async (expense) => {
    setExpenseError(false);
    try {
      if (editingExpenseId === null) {
        await history.createExpense(expense);
      } else {
        await history.updateExpense(editingExpenseId, expense);
        setEditingExpenseId(null);
      }
      expenseForm.reset({
        accountId: String(expense.accountId),
        description: '',
        amount: '',
        transactionDate: expense.transactionDate,
      });
    } catch {
      setExpenseError(true);
    }
  });

  function startEditing(transaction: AccountTransaction) {
    setExpenseError(false);
    setEditingExpenseId(transaction.id);
    expenseForm.reset({
      accountId: String(transaction.accountId),
      description: transaction.description,
      amount: transaction.amount.toFixed(2).replace('.', ','),
      transactionDate: transaction.transactionDate,
    });
    expenseHeading.current?.focus();
  }

  function cancelEditing() {
    setExpenseError(false);
    setEditingExpenseId(null);
    expenseForm.reset({
      accountId: expenseForm.getValues('accountId'),
      description: '',
      amount: '',
      transactionDate: history.today,
    });
  }

  async function confirmDelete() {
    if (!pendingDelete || isDeleting) return;

    setDeleteError(false);
    setIsDeleting(true);
    try {
      await history.deleteExpense(pendingDelete.id);
      setPendingDelete(null);
    } catch {
      setDeleteError(true);
    } finally {
      setIsDeleting(false);
    }
  }

  return (
    <Stack spacing={3}>
      <Typography variant="h4" component="h1">
        Livro-caixa
      </Typography>

      <Stack component="form" aria-label="Nova conta manual" spacing={2} onSubmit={submitAccount} noValidate>
        <Typography variant="h6" component="h2">
          Nova conta manual
        </Typography>
        {accountError && <Alert severity="error">Não foi possível cadastrar a conta. Tente novamente.</Alert>}
        <TextField
          label="Nome da conta"
          {...accountForm.register('name')}
          error={!!accountErrors.name}
          helperText={accountErrors.name?.message}
        />
        <Button
          type="submit"
          variant="outlined"
          disabled={accountForm.formState.isSubmitting || history.accountsStatus !== 'ready'}
        >
          Criar conta
        </Button>
      </Stack>

      <Stack component="form" aria-labelledby="expense-heading" spacing={2} onSubmit={submitExpense} noValidate>
        <Typography variant="h6" component="h2" id="expense-heading" tabIndex={-1} ref={expenseHeading}>
          {isEditing ? 'Editar despesa' : 'Nova despesa'}
        </Typography>
        {history.accountsStatus === 'loading' && <CircularProgress size={24} aria-label="Carregando contas" />}
        {history.accountsStatus === 'error' && (
          <Alert severity="error" action={<Button onClick={history.retryAccounts}>Tentar novamente</Button>}>
            Não foi possível carregar as contas.
          </Alert>
        )}
        {history.accountsStatus === 'ready' && history.accounts.length === 0 && (
          <Alert severity="info">Crie uma conta manual para lançar a primeira despesa.</Alert>
        )}
        {expenseError && <Alert severity="error">Não foi possível salvar a despesa. Tente novamente.</Alert>}
        <Controller
          name="accountId"
          control={expenseForm.control}
          render={({ field: { ref, ...field } }) => (
            <TextField
              {...field}
              inputRef={ref}
              select
              label="Conta"
              disabled={history.accountsStatus !== 'ready' || history.accounts.length === 0}
              error={!!expenseErrors.accountId}
              helperText={expenseErrors.accountId?.message}
            >
              <MenuItem value="">Selecione uma conta</MenuItem>
              {history.accounts.map((account) => (
                <MenuItem key={account.id} value={String(account.id)}>
                  {account.name}
                </MenuItem>
              ))}
            </TextField>
          )}
        />
        <TextField
          label="Descrição"
          {...expenseForm.register('description')}
          error={!!expenseErrors.description}
          helperText={expenseErrors.description?.message}
        />
        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
          <TextField
            label="Data da movimentação"
            type="date"
            slotProps={{ inputLabel: { shrink: true } }}
            {...expenseForm.register('transactionDate')}
            error={!!expenseErrors.transactionDate}
            helperText={expenseErrors.transactionDate?.message}
            fullWidth
          />
          <TextField
            label="Valor (R$)"
            slotProps={{ htmlInput: { inputMode: 'decimal' } }}
            {...expenseForm.register('amount')}
            error={!!expenseErrors.amount}
            helperText={expenseErrors.amount?.message}
            fullWidth
          />
        </Stack>
        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
          {isEditing && (
            <Button type="button" onClick={cancelEditing} disabled={expenseForm.formState.isSubmitting}>
              Cancelar edição
            </Button>
          )}
          <Button
            type="submit"
            variant="contained"
            disabled={
              expenseForm.formState.isSubmitting || history.accountsStatus !== 'ready' || history.accounts.length === 0
            }
          >
            {isEditing ? 'Salvar alterações' : 'Lançar despesa'}
          </Button>
        </Stack>
      </Stack>

      <Stack spacing={2} component="section" aria-labelledby="history-title">
        <Typography variant="h6" component="h2" id="history-title">
          Histórico do mês
        </Typography>
        <TextField
          label="Mês"
          type="month"
          slotProps={{ inputLabel: { shrink: true } }}
          value={history.month}
          onChange={(event) => {
            if (/^\d{4}-\d{2}$/.test(event.target.value)) history.setMonth(event.target.value);
          }}
        />
        {history.historyStatus === 'loading' && <CircularProgress size={24} aria-label="Carregando histórico" />}
        {history.historyStatus === 'error' && (
          <Alert severity="error" action={<Button onClick={history.retryHistory}>Tentar novamente</Button>}>
            Não foi possível carregar o histórico.
          </Alert>
        )}
        {history.historyStatus === 'ready' &&
          (history.transactions.length === 0 ? (
            <Typography color="text.secondary">Nenhum lançamento neste mês.</Typography>
          ) : (
            <TableContainer component={Paper} variant="outlined">
              <Table aria-label="Lançamentos do mês" size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Data</TableCell>
                    <TableCell>Descrição</TableCell>
                    <TableCell>Conta</TableCell>
                    <TableCell align="right">Valor</TableCell>
                    <TableCell align="right">Ações</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {history.transactions.map((transaction) => (
                    <TableRow key={transaction.id}>
                      <TableCell>{transaction.transactionDate.split('-').reverse().join('/')}</TableCell>
                      <TableCell>{transaction.description}</TableCell>
                      <TableCell>{transaction.accountName}</TableCell>
                      <TableCell align="right">{formatCurrency(transaction.amount)}</TableCell>
                      <TableCell align="right">
                        {transaction.isManualExpense && (
                          <>
                            <Button
                              size="small"
                              aria-label={`Editar ${transaction.description}`}
                              disabled={isEditing || expenseForm.formState.isSubmitting}
                              onClick={() => startEditing(transaction)}
                            >
                              Editar
                            </Button>
                            <Button
                              size="small"
                              color="error"
                              aria-label={`Excluir ${transaction.description}`}
                              disabled={isEditing || expenseForm.formState.isSubmitting}
                              onClick={() => {
                                setDeleteError(false);
                                setPendingDelete(transaction);
                              }}
                            >
                              Excluir
                            </Button>
                          </>
                        )}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>
          ))}
      </Stack>
      <ConfirmDialog
        open={pendingDelete !== null}
        title="Excluir despesa"
        message={
          deleteError
            ? 'Não foi possível excluir a despesa. Tente novamente.'
            : `Excluir a despesa “${pendingDelete?.description ?? ''}” do histórico?`
        }
        isConfirming={isDeleting}
        onConfirm={() => void confirmDelete()}
        onCancel={() => setPendingDelete(null)}
      />
    </Stack>
  );
}
