import {
  Alert,
  Box,
  Button,
  CircularProgress,
  Dialog,
  DialogContent,
  DialogTitle,
  Stack,
  Typography,
  useMediaQuery,
} from '@mui/material';
import { useTheme } from '@mui/material/styles';
import { visuallyHidden } from '@mui/utils';
import { useEffect, useRef, useState } from 'react';

import { BillingMonthForm } from '../components/common/BillingMonthForm';
import { ConfirmDialog } from '../components/common/ConfirmDialog';
import { MonthControls } from '../components/common/MonthControls';
import { CreateCategoryDialog } from '../components/history/CreateCategoryDialog';
import { HistoryEntries } from '../components/history/HistoryEntries';
import { HistoryFilters } from '../components/history/HistoryFilters';
import { HistoryFrame } from '../components/history/HistoryFrame';
import { HistoryTotals } from '../components/history/HistoryTotals';
import { ManualAccountDialog } from '../components/history/ManualAccountDialog';
import { ManualTransactionDialog } from '../components/history/ManualTransactionDialog';
import { TransactionCategoryDialog } from '../components/history/TransactionCategoryDialog';
import { useHistory } from '../hooks/useHistory';
import { eoraTokens } from '../theme/eoraTokens';
import type {
  AccountKind,
  AccountTransaction,
  ManualTransactionKind,
  ManualTransactionRequest,
  ManualTransferRequest,
} from '../types/history';
import { manualKindByType, manualTransactionLabels } from '../types/history';
import type { HistoryLinkFilters } from '../utils/historyLinks';

type LedgerDialog =
  | { type: 'create-entry' }
  | { type: 'create-account' }
  | { type: 'create-category' }
  | { type: 'classify-entry'; entry: AccountTransaction }
  | { type: 'edit-entry'; entry: AccountTransaction }
  | { type: 'review-billing-month'; entry: AccountTransaction }
  | { type: 'delete-entry'; entry: AccountTransaction };

function isKeyboardActivation(event: Event) {
  // O navegador usa detalhe zero para um clique disparado por teclado.
  return event instanceof MouseEvent && event.detail === 0;
}

export function HistoryPage({ initialFilters }: { initialFilters?: HistoryLinkFilters }) {
  const theme = useTheme();
  const desktop = useMediaQuery(theme.breakpoints.up('sm'), { defaultMatches: true, noSsr: true });
  const history = useHistory(initialFilters);
  const [panel, setPanel] = useState<'actions' | 'filters' | null>(null);
  const [draft, setDraft] = useState<{ accountId: number | null; date: string }>({
    accountId: null,
    date: history.today,
  });
  const [dialog, setDialog] = useState<LedgerDialog | null>(null);
  const [isDeleting, setIsDeleting] = useState(false);
  const [deleteError, setDeleteError] = useState(false);
  const [editConflict, setEditConflict] = useState('');
  const [categoryReviewed, setCategoryReviewed] = useState(false);
  const createEntryKey = useRef<string | null>(null);
  const historyHeading = useRef<HTMLHeadingElement>(null);
  const focusHistoryOnClose = useRef(false);
  const retryHistoryButton = useRef<HTMLButtonElement>(null);
  const focusHistoryAfterRequest = useRef(false);
  const actionsButton = useRef<HTMLButtonElement>(null);
  const createCategoryButton = useRef<HTMLButtonElement>(null);
  const retryCategoriesButton = useRef<HTMLButtonElement>(null);
  const focusCategoriesAfterRetry = useRef(false);
  const accountsReady = history.accountsStatus === 'ready';
  const categoriesReady = history.categoriesStatus === 'ready';
  const reviewingCategories = history.query.pendingCategoryReview;
  const editingEntry = dialog?.type === 'edit-entry' ? dialog.entry : null;
  const pendingDelete = dialog?.type === 'delete-entry' ? dialog.entry : null;
  const entryToDelete = pendingDelete ? manualTransactionLabels[manualKindByType[pendingDelete.type]] : '';
  const visibilityAction = pendingDelete?.isImported ? (pendingDelete.isStricken ? 'Restaurar' : 'Riscar') : undefined;
  const { result } = history;
  const historyReady = history.historyStatus === 'ready' && result !== null;

  useEffect(() => {
    if (dialog === null && focusHistoryOnClose.current) {
      focusHistoryOnClose.current = false;
      historyHeading.current?.focus();
    }
  }, [dialog]);

  useEffect(() => {
    if (!focusHistoryAfterRequest.current || history.historyStatus === 'loading') return;

    focusHistoryAfterRequest.current = false;
    if (document.activeElement !== document.body) return;

    const target = history.historyStatus === 'error' ? retryHistoryButton.current : historyHeading.current;
    target?.focus();
  }, [history.historyStatus]);

  useEffect(() => {
    if (!focusCategoriesAfterRetry.current || history.categoriesStatus === 'loading') return;

    focusCategoriesAfterRetry.current = false;
    if (document.activeElement !== document.body) return;

    const target =
      history.categoriesStatus === 'error'
        ? retryCategoriesButton.current
        : (createCategoryButton.current ?? actionsButton.current);
    target?.focus();
  }, [history.categoriesStatus]);

  function closeDialog() {
    if (editingEntry) setEditConflict('');
    setDialog(null);
  }

  function closeAfterHistoryChange() {
    // A edição ou exclusão pode remover do histórico o botão que abriu o diálogo.
    focusHistoryOnClose.current = true;
    closeDialog();
  }

  async function changeEntry(action: Promise<void>, showConflictDetail = false) {
    setEditConflict('');
    try {
      await action;
    } catch (error) {
      const conflict = history.getConflict(error);
      if (!conflict) throw error;
      const detail = showConflictDetail ? conflict.detail : undefined;
      setEditConflict(detail || 'O lançamento foi alterado. Confira os dados atualizados antes de tentar novamente.');
      if (editingEntry) return false;
      closeAfterHistoryChange();
      return false;
    }
    closeAfterHistoryChange();
    return true;
  }

  async function createAccount(name: string, kind: AccountKind) {
    const account = await history.createAccount(name, kind);
    setDraft((current) => ({ ...current, accountId: account.id }));
    closeDialog();
  }

  async function saveEntry(kind: ManualTransactionKind, entry: ManualTransactionRequest | ManualTransferRequest) {
    if (editingEntry) {
      if (!(await changeEntry(history.updateEntry(kind, editingEntry, entry)))) return;
    } else {
      createEntryKey.current ??= crypto.randomUUID();
      await history.createEntry(kind, entry, createEntryKey.current);
      closeDialog();
    }

    setDraft({ accountId: entry.accountId, date: entry.transactionDate });
  }

  async function confirmDelete() {
    if (!pendingDelete || isDeleting) return;

    setDeleteError(false);
    setIsDeleting(true);
    try {
      const kind = manualKindByType[pendingDelete.type];
      if (pendingDelete.isImported) await changeEntry(history.setStricken(pendingDelete), true);
      else await changeEntry(history.deleteEntry(kind, pendingDelete), kind === 'transfer');
    } catch {
      setDeleteError(true);
    } finally {
      setIsDeleting(false);
    }
  }

  return (
    <Stack spacing={{ xs: 2, sm: 3 }} useFlexGap>
      {editConflict && !editingEntry && (
        <Alert severity="warning" onClose={() => setEditConflict('')}>
          {editConflict}
        </Alert>
      )}
      {categoryReviewed && (
        <Alert severity="success" role="status" onClose={() => setCategoryReviewed(false)}>
          Classificação revisada.
        </Alert>
      )}
      <Stack
        direction={{ xs: 'column', sm: 'row' }}
        spacing={{ xs: 1, sm: 2 }}
        useFlexGap
        sx={{ justifyContent: 'space-between', alignItems: { sm: 'center' } }}
      >
        <Typography variant="h4" component="h1" sx={desktop ? undefined : visuallyHidden}>
          Livro-caixa
        </Typography>
        {!desktop && (
          <>
            <MonthControls fullMonth month={history.query.month} onChange={history.setMonth} />
            <Stack direction="row" sx={{ justifyContent: 'space-between' }}>
              <Button
                variant="outlined"
                aria-expanded={panel === 'filters'}
                onClick={() => setPanel(panel === 'filters' ? null : 'filters')}
              >
                Filtros
                {history.query.accountId || history.query.category !== null || history.query.type !== null
                  ? ' · ativos'
                  : ''}
              </Button>
              <Button
                ref={actionsButton}
                variant="outlined"
                aria-expanded={panel === 'actions'}
                onClick={() => setPanel(panel === 'actions' ? null : 'actions')}
              >
                Ações
              </Button>
            </Stack>
          </>
        )}
        {(desktop || panel === 'actions') && (
          <Stack
            direction="row"
            useFlexGap
            sx={{
              display: { xs: 'grid', sm: 'flex' },
              gridTemplateColumns: 'repeat(2,minmax(0,1fr))',
              gap: 2,
              flexWrap: 'wrap',
            }}
          >
            <Button
              variant={history.query.stricken ? 'contained' : 'outlined'}
              aria-pressed={!!history.query.stricken}
              onClick={() => history.setStrickenFilter(!history.query.stricken)}
            >
              Lançamentos riscados
            </Button>
            <Button
              variant={reviewingCategories ? 'contained' : 'outlined'}
              aria-pressed={reviewingCategories}
              sx={{ minHeight: { xs: eoraTokens.touchTarget } }}
              onClick={() => {
                setCategoryReviewed(false);
                history.setPendingCategoryReview(!reviewingCategories);
              }}
            >
              Revisar classificações
            </Button>
            <Button
              variant="outlined"
              aria-haspopup="dialog"
              disabled={!accountsReady}
              onClick={() => setDialog({ type: 'create-account' })}
            >
              Nova conta
            </Button>
            <Button
              ref={createCategoryButton}
              variant="outlined"
              aria-haspopup="dialog"
              disabled={!categoriesReady}
              onClick={() => setDialog({ type: 'create-category' })}
            >
              Nova categoria
            </Button>
          </Stack>
        )}
      </Stack>

      {history.accountsStatus === 'loading' && <CircularProgress size={24} aria-label="Carregando contas" />}
      {history.accountsStatus === 'error' && (
        <Alert severity="error" action={<Button onClick={history.retryAccounts}>Tentar novamente</Button>}>
          Não foi possível carregar as contas.
        </Alert>
      )}
      {history.categoriesStatus === 'loading' && <CircularProgress size={24} aria-label="Carregando categorias" />}
      {history.categoriesStatus === 'error' && (
        <Alert
          severity="error"
          action={
            <Button
              ref={retryCategoriesButton}
              onClick={(event) => {
                focusCategoriesAfterRetry.current = isKeyboardActivation(event.nativeEvent);
                history.retryCategories();
              }}
            >
              Tentar novamente
            </Button>
          }
        >
          Não foi possível carregar as categorias.
        </Alert>
      )}

      <Stack spacing={2} useFlexGap component="section" aria-labelledby="history-title">
        <Typography
          variant="h6"
          component="h2"
          id="history-title"
          sx={!desktop && !reviewingCategories && !history.query.stricken ? visuallyHidden : undefined}
          tabIndex={-1}
          ref={historyHeading}
        >
          {reviewingCategories
            ? 'Revisão de classificações'
            : history.query.stricken
              ? 'Riscados no mês'
              : 'Histórico do mês'}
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
              xs: desktop || panel === 'filters' ? '"filters" "entries" "totals"' : '"entries" "totals"',
              md: '"entries filters" "entries totals" "entries ."',
            },
            gridTemplateRows: { md: 'auto auto 1fr' },
          }}
        >
          {(desktop || panel === 'filters') && (
            <HistoryFilters
              query={history.query}
              accounts={history.accounts}
              categories={history.categories}
              accountsReady={accountsReady}
              categoriesReady={categoriesReady}
              onMonthChange={desktop ? history.setMonth : undefined}
              onAccountChange={history.setAccount}
              onTypeChange={history.setType}
              onCategoryChange={history.setCategoryFilter}
            />
          )}
          <Box sx={{ gridArea: 'entries', minWidth: 0 }} aria-busy={history.historyStatus === 'loading'}>
            {history.historyStatus === 'loading' && (
              <CircularProgress
                size={24}
                aria-label={reviewingCategories ? 'Carregando classificações' : 'Carregando histórico'}
              />
            )}
            {history.historyStatus === 'error' && (
              <Alert
                severity="error"
                action={
                  <Button
                    ref={retryHistoryButton}
                    onClick={(event) => {
                      focusHistoryAfterRequest.current = isKeyboardActivation(event.nativeEvent);
                      history.retryHistory();
                    }}
                  >
                    Tentar novamente
                  </Button>
                }
              >
                {reviewingCategories
                  ? 'Não foi possível carregar as classificações.'
                  : 'Não foi possível carregar o histórico.'}
              </Alert>
            )}
            {historyReady && (
              <HistoryFrame hasMore={history.hasMore} status={history.moreStatus} onLoadMore={history.loadMore}>
                <HistoryEntries
                  desktop={desktop}
                  transactions={result.items}
                  hasClassificationFilters={history.query.type !== null || history.query.category !== null}
                  reviewingCategories={reviewingCategories}
                  editDisabled={!accountsReady}
                  categoryActionsDisabled={!categoriesReady}
                  onClassify={(entry) => setDialog({ type: 'classify-entry', entry })}
                  onEdit={(entry) => setDialog({ type: 'edit-entry', entry })}
                  onReviewBillingMonth={(entry) => setDialog({ type: 'review-billing-month', entry })}
                  onDelete={(transaction) => {
                    setDeleteError(false);
                    setDialog({ type: 'delete-entry', entry: transaction });
                  }}
                />
              </HistoryFrame>
            )}
          </Box>
          {historyReady && !reviewingCategories && !history.query.stricken && (
            <Box sx={{ gridArea: 'totals' }}>
              <HistoryTotals
                incomeDecimal={result.incomeDecimal}
                expenseDecimal={result.expenseDecimal}
                netMovementDecimal={result.netMovementDecimal}
              />
            </Box>
          )}
        </Box>
        <Stack
          direction={{ xs: 'column', sm: 'row' }}
          spacing={3}
          useFlexGap
          sx={{ justifyContent: 'space-between', alignItems: { sm: 'center' } }}
        >
          {!reviewingCategories && (
            <Button
              variant="contained"
              aria-haspopup="dialog"
              disabled={!accountsReady}
              onClick={() => {
                createEntryKey.current = null;
                setDialog({ type: 'create-entry' });
              }}
              startIcon={<span aria-hidden="true">+</span>}
              sx={{ ml: { sm: 'auto' } }}
            >
              Novo lançamento
            </Button>
          )}
        </Stack>
      </Stack>
      {dialog?.type === 'create-account' && <ManualAccountDialog onCreate={createAccount} onClose={closeDialog} />}
      {dialog?.type === 'review-billing-month' && (
        <Dialog open onClose={closeDialog} aria-labelledby="billing-month-title" fullWidth maxWidth="xs">
          <DialogTitle id="billing-month-title">Mês da fatura</DialogTitle>
          <DialogContent>
            <BillingMonthForm
              month={
                dialog.entry.reviewedBillingMonth ?? dialog.entry.billingDueDate ?? dialog.entry.billingForecastMonth
              }
              purchaseDate={dialog.entry.transactionDate}
              onCancel={closeDialog}
              onSave={async (month) => {
                await changeEntry(history.reviewBillingMonth(dialog.entry, month), true);
              }}
            />
          </DialogContent>
        </Dialog>
      )}
      {dialog?.type === 'create-category' && (
        <CreateCategoryDialog
          onClose={closeDialog}
          onCreate={async (name) => {
            await history.createCategory(name);
            closeDialog();
          }}
        />
      )}
      {dialog?.type === 'classify-entry' && (
        <TransactionCategoryDialog
          transaction={dialog.entry}
          categories={history.categories}
          onClose={closeDialog}
          onSave={async (categoryId) => {
            setCategoryReviewed(false);
            const saved = await changeEntry(history.setTransactionCategory(dialog.entry, categoryId));
            if (reviewingCategories && saved) setCategoryReviewed(true);
          }}
        />
      )}
      {(dialog?.type === 'create-entry' || dialog?.type === 'edit-entry') && (
        <ManualTransactionDialog
          accounts={history.accounts}
          defaultAccountId={draft.accountId ?? history.query.accountId}
          defaultDate={draft.date}
          transaction={editingEntry}
          conflict={editingEntry ? editConflict : undefined}
          onSave={saveEntry}
          onClose={closeDialog}
        />
      )}
      {pendingDelete && (
        <ConfirmDialog
          open
          title={visibilityAction ? visibilityAction + ' lançamento?' : 'Excluir ' + entryToDelete}
          message={
            visibilityAction
              ? pendingDelete.isStricken
                ? `“${pendingDelete.description}” volta ao Livro-caixa e aos totais.`
                : `“${pendingDelete.description}” sai do Livro-caixa e dos totais. Você pode restaurar o lançamento em Lançamentos riscados.`
              : 'Excluir a ' + entryToDelete + ' “' + pendingDelete.description + '” do histórico?'
          }
          error={deleteError ? 'Não foi possível concluir a ação. Tente novamente.' : undefined}
          confirmLabel={visibilityAction ?? 'Excluir'}
          confirmColor={pendingDelete.isStricken ? 'primary' : 'error'}
          isConfirming={isDeleting}
          onConfirm={() => void confirmDelete()}
          onCancel={closeDialog}
        />
      )}
    </Stack>
  );
}
