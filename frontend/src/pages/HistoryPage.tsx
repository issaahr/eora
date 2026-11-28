import { Alert, Button, CircularProgress, Stack, TextField, Typography } from '@mui/material';
import { useState } from 'react';

import { ConfirmDialog } from '../components/common/ConfirmDialog';
import { HistoryTable } from '../components/history/HistoryTable';
import { ManualAccountForm } from '../components/history/ManualAccountForm';
import { ManualExpenseForm } from '../components/history/ManualExpenseForm';
import { useHistory } from '../hooks/useHistory';
import type { AccountTransaction, ManualExpenseRequest } from '../types/history';

export function HistoryPage() {
  const history = useHistory();
  const [draft, setDraft] = useState<{ accountId: number | null; date: string }>({
    accountId: null,
    date: history.today,
  });
  const [editingExpense, setEditingExpense] = useState<AccountTransaction | null>(null);
  const [isSaving, setIsSaving] = useState(false);
  const [pendingDelete, setPendingDelete] = useState<AccountTransaction | null>(null);
  const [isDeleting, setIsDeleting] = useState(false);
  const [deleteError, setDeleteError] = useState(false);
  const accountsReady = history.accountsStatus === 'ready';

  async function createAccount(name: string) {
    const account = await history.createAccount(name);
    setDraft((current) => ({ ...current, accountId: account.id }));
  }

  async function saveExpense(expense: ManualExpenseRequest) {
    setIsSaving(true);
    try {
      if (editingExpense) {
        await history.updateExpense(editingExpense.id, expense);
        setEditingExpense(null);
      } else {
        await history.createExpense(expense);
      }

      setDraft({ accountId: expense.accountId, date: expense.transactionDate });
    } finally {
      setIsSaving(false);
    }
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

      <ManualAccountForm disabled={!accountsReady} onCreate={createAccount} />

      <ManualExpenseForm
        key={editingExpense?.id ?? 'new'}
        accounts={history.accounts}
        defaultAccountId={draft.accountId}
        defaultDate={draft.date}
        transaction={editingExpense}
        disabled={!accountsReady || history.accounts.length === 0}
        onSave={saveExpense}
        onCancel={() => setEditingExpense(null)}
      >
        {history.accountsStatus === 'loading' && <CircularProgress size={24} aria-label="Carregando contas" />}
        {history.accountsStatus === 'error' && (
          <Alert severity="error" action={<Button onClick={history.retryAccounts}>Tentar novamente</Button>}>
            Não foi possível carregar as contas.
          </Alert>
        )}
        {accountsReady && history.accounts.length === 0 && (
          <Alert severity="info">Crie uma conta manual para lançar a primeira despesa.</Alert>
        )}
      </ManualExpenseForm>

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
        {history.historyStatus === 'ready' && (
          <HistoryTable
            transactions={history.transactions}
            actionsDisabled={editingExpense !== null || isSaving}
            onEdit={setEditingExpense}
            onDelete={(transaction) => {
              setDeleteError(false);
              setPendingDelete(transaction);
            }}
          />
        )}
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
