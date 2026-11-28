import {
  Alert,
  Box,
  Button,
  CircularProgress,
  MenuItem,
  Pagination,
  Paper,
  Stack,
  TextField,
  ToggleButton,
  ToggleButtonGroup,
  Typography,
  useMediaQuery,
} from '@mui/material';
import { useTheme } from '@mui/material/styles';
import { useState } from 'react';

import { ConfirmDialog } from '../components/common/ConfirmDialog';
import { HistoryEntries } from '../components/history/HistoryEntries';
import { HistoryTotals } from '../components/history/HistoryTotals';
import { ManualAccountForm } from '../components/history/ManualAccountForm';
import { ManualTransactionForm } from '../components/history/ManualTransactionForm';
import { useHistory } from '../hooks/useHistory';
import { eoraTokens } from '../theme/eoraTokens';
import type {
  AccountTransaction,
  ManualTransactionKind,
  ManualTransactionRequest,
  ManualTransferRequest,
} from '../types/history';
import { manualTransactionLabels } from '../types/history';
import { TransactionType } from '../types/transaction';

const KIND_BY_TYPE: Record<TransactionType, ManualTransactionKind> = {
  [TransactionType.Expense]: 'expense',
  [TransactionType.Income]: 'income',
  [TransactionType.Transfer]: 'transfer',
};

export function HistoryPage() {
  const theme = useTheme();
  const desktop = useMediaQuery(theme.breakpoints.up('sm'), { defaultMatches: true, noSsr: true });
  const history = useHistory();
  const [draft, setDraft] = useState<{ accountId: number | null; date: string }>({
    accountId: null,
    date: history.today,
  });
  const [editingEntry, setEditingEntry] = useState<AccountTransaction | null>(null);
  const [kind, setKind] = useState<ManualTransactionKind>('expense');
  const [isSaving, setIsSaving] = useState(false);
  const [pendingDelete, setPendingDelete] = useState<AccountTransaction | null>(null);
  const [isDeleting, setIsDeleting] = useState(false);
  const [deleteError, setDeleteError] = useState(false);
  const accountsReady = history.accountsStatus === 'ready';
  const formKind = editingEntry ? KIND_BY_TYPE[editingEntry.type] : kind;
  const isTransfer = formKind === 'transfer';
  const entryToDelete = pendingDelete ? manualTransactionLabels[KIND_BY_TYPE[pendingDelete.type]] : '';
  const { result } = history;
  const historyReady = history.historyStatus === 'ready' && result !== null;
  const pageCount = result ? Math.ceil(result.totalCount / result.pageSize) : 0;

  async function createAccount(name: string) {
    const account = await history.createAccount(name);
    setDraft((current) => ({ ...current, accountId: account.id }));
  }

  async function saveEntry(entry: ManualTransactionRequest | ManualTransferRequest) {
    setIsSaving(true);
    try {
      if (editingEntry) {
        await history.updateEntry(formKind, editingEntry.id, entry);
        setEditingEntry(null);
      } else {
        await history.createEntry(formKind, entry);
      }

      setDraft({ accountId: entry.accountId, date: entry.transactionDate });
    } finally {
      setIsSaving(false);
    }
  }

  async function confirmDelete() {
    if (!pendingDelete || isDeleting) return;

    setDeleteError(false);
    setIsDeleting(true);
    try {
      await history.deleteEntry(KIND_BY_TYPE[pendingDelete.type], pendingDelete.id);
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

      <ToggleButtonGroup
        aria-label="Tipo de lançamento"
        value={formKind}
        exclusive
        size="small"
        disabled={editingEntry !== null || isSaving}
        onChange={(_, value: ManualTransactionKind | null) => {
          if (value) setKind(value);
        }}
      >
        <ToggleButton value="expense">Despesa</ToggleButton>
        <ToggleButton value="income">Receita</ToggleButton>
        <ToggleButton value="transfer">Transferência</ToggleButton>
      </ToggleButtonGroup>
      <ManualTransactionForm
        key={editingEntry?.id ?? formKind}
        kind={formKind}
        accounts={history.accounts}
        defaultAccountId={draft.accountId}
        defaultDate={draft.date}
        transaction={editingEntry}
        disabled={!accountsReady || history.accounts.length < (isTransfer ? 2 : 1)}
        onSave={saveEntry}
        onCancel={() => setEditingEntry(null)}
      >
        {history.accountsStatus === 'loading' && <CircularProgress size={24} aria-label="Carregando contas" />}
        {history.accountsStatus === 'error' && (
          <Alert severity="error" action={<Button onClick={history.retryAccounts}>Tentar novamente</Button>}>
            Não foi possível carregar as contas.
          </Alert>
        )}
        {accountsReady && !isTransfer && history.accounts.length === 0 && (
          <Alert severity="info">Crie uma conta manual para registrar um lançamento.</Alert>
        )}
        {accountsReady && isTransfer && history.accounts.length < 2 && (
          <Alert severity="info">Cadastre duas contas para lançar uma transferência.</Alert>
        )}
      </ManualTransactionForm>

      <Stack spacing={2} component="section" aria-labelledby="history-title">
        <Typography variant="h6" component="h2" id="history-title">
          Histórico do mês
        </Typography>
        <Box
          sx={{
            display: 'grid',
            gap: 3,
            alignItems: 'start',
            gridTemplateColumns: {
              xs: 'minmax(0, 1fr)',
              md: `minmax(0, 1fr) minmax(0, ${eoraTokens.ledger.sidebarWidth})`,
            },
            gridTemplateAreas: {
              xs: '"filters" "entries" "totals"',
              md: '"entries filters" "entries totals" "entries ."',
            },
            gridTemplateRows: { md: 'auto auto 1fr' },
          }}
        >
          <Paper
            component={Stack}
            variant="outlined"
            direction={{ xs: 'column', sm: 'row', md: 'column' }}
            spacing={3}
            sx={{ gridArea: 'filters', p: 3, borderColor: 'text.primary' }}
          >
            <TextField
              label="Mês"
              type="month"
              slotProps={{ inputLabel: { shrink: true } }}
              value={history.query.month}
              onChange={(event) => {
                if (/^\d{4}-\d{2}$/.test(event.target.value)) history.setMonth(event.target.value);
              }}
              fullWidth
            />
            <TextField
              select
              label="Filtrar por conta"
              value={history.query.accountId ?? ''}
              disabled={!accountsReady}
              onChange={(event) => history.setAccount(event.target.value ? Number(event.target.value) : null)}
              fullWidth
            >
              <MenuItem value="">Todas as contas</MenuItem>
              {history.accounts.map((account) => (
                <MenuItem key={account.id} value={account.id}>
                  {account.name}
                </MenuItem>
              ))}
            </TextField>
          </Paper>
          <Box sx={{ gridArea: 'entries', minWidth: 0 }} aria-busy={history.historyStatus === 'loading'}>
            {history.historyStatus === 'loading' && <CircularProgress size={24} aria-label="Carregando histórico" />}
            {history.historyStatus === 'error' && (
              <Alert severity="error" action={<Button onClick={history.retryHistory}>Tentar novamente</Button>}>
                Não foi possível carregar o histórico.
              </Alert>
            )}
            {historyReady && (
              <HistoryEntries
                desktop={desktop}
                transactions={result.items}
                actionsDisabled={editingEntry !== null || isSaving}
                onEdit={setEditingEntry}
                onDelete={(transaction) => {
                  setDeleteError(false);
                  setPendingDelete(transaction);
                }}
              />
            )}
          </Box>
          {historyReady && (
            <Box sx={{ gridArea: 'totals' }}>
              <HistoryTotals
                incomeDecimal={result.incomeDecimal}
                expenseDecimal={result.expenseDecimal}
                netMovementDecimal={result.netMovementDecimal}
              />
            </Box>
          )}
        </Box>
        {historyReady && pageCount > 1 && (
          <Stack spacing={2} sx={{ alignItems: 'center' }}>
            <Typography variant="body2" color="text.secondary">
              Página {result.page} de {pageCount}
            </Typography>
            <Pagination
              aria-label="Páginas do histórico"
              page={result.page}
              count={pageCount}
              siblingCount={desktop ? 1 : 0}
              onChange={(_, page) => history.setPage(page)}
              getItemAriaLabel={(type, page) => {
                if (type === 'previous') return 'Página anterior';
                if (type === 'next') return 'Próxima página';
                return type === 'page' ? 'Página ' + page : '';
              }}
              sx={{ '& .MuiPagination-ul': { justifyContent: 'center' } }}
            />
          </Stack>
        )}
      </Stack>
      <ConfirmDialog
        open={pendingDelete !== null}
        title={`Excluir ${entryToDelete}`}
        message={
          deleteError
            ? `Não foi possível excluir a ${entryToDelete}. Tente novamente.`
            : `Excluir a ${entryToDelete} “${pendingDelete?.description ?? ''}” do histórico?`
        }
        isConfirming={isDeleting}
        onConfirm={() => void confirmDelete()}
        onCancel={() => setPendingDelete(null)}
      />
    </Stack>
  );
}
