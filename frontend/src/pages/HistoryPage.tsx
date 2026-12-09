import { Alert, Box, Button, CircularProgress, Stack, Typography, useMediaQuery } from '@mui/material';
import { useTheme } from '@mui/material/styles';
import { visuallyHidden } from '@mui/utils';
import { useEffect, useRef, useState } from 'react';

import { HistoryActions, type HistoryPanel } from '../components/history/HistoryActions';
import { HistoryDialogs, type LedgerDialog } from '../components/history/HistoryDialogs';
import { HistoryEntries } from '../components/history/HistoryEntries';
import { HistoryFilters } from '../components/history/HistoryFilters';
import { HistoryFrame } from '../components/history/HistoryFrame';
import { HistoryTotals } from '../components/history/HistoryTotals';
import { useHistory } from '../hooks/useHistory';
import { eoraTokens } from '../theme/eoraTokens';
import type {
  AccountKind,
  ManualTransactionKind,
  ManualTransactionRequest,
  ManualTransferRequest,
} from '../types/history';
import { manualKindByType } from '../types/history';
import type { HistoryLinkFilters } from '../utils/historyLinks';

function isKeyboardActivation(event: Event) {
  // O navegador usa detalhe zero para um clique disparado por teclado.
  return event instanceof MouseEvent && event.detail === 0;
}

export function HistoryPage({ initialFilters }: { initialFilters?: HistoryLinkFilters }) {
  const theme = useTheme();
  const desktop = useMediaQuery(theme.breakpoints.up('sm'), { defaultMatches: true, noSsr: true });
  const history = useHistory(initialFilters);
  const [panel, setPanel] = useState<HistoryPanel>(null);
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
      <HistoryActions
        desktop={desktop}
        query={history.query}
        panel={panel}
        accountsReady={accountsReady}
        categoriesReady={categoriesReady}
        actionsButtonRef={actionsButton}
        createCategoryButtonRef={createCategoryButton}
        onPanelChange={setPanel}
        onMonthChange={history.setMonth}
        onCreateEntry={() => {
          createEntryKey.current = null;
          setDialog({ type: 'create-entry' });
        }}
        onToggleStricken={() => history.setStrickenFilter(!history.query.stricken)}
        onReviewCategories={() => {
          setCategoryReviewed(false);
          history.setPendingCategoryReview(!reviewingCategories);
        }}
        onCreateAccount={() => setDialog({ type: 'create-account' })}
        onCreateCategory={() => setDialog({ type: 'create-category' })}
      />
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
          sx={!reviewingCategories && !history.query.stricken ? visuallyHidden : undefined}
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
            gap: eoraTokens.layout.panelGap,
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
      </Stack>
      <HistoryDialogs
        dialog={dialog}
        accounts={history.accounts}
        categories={history.categories}
        defaultAccountId={draft.accountId ?? history.query.accountId}
        defaultDate={draft.date}
        editConflict={editConflict}
        deleteError={deleteError}
        isDeleting={isDeleting}
        onClose={closeDialog}
        onCreateAccount={createAccount}
        onCreateCategory={async (name) => {
          await history.createCategory(name);
          closeDialog();
        }}
        onSaveEntry={saveEntry}
        onReviewBillingMonth={(entry, month) => changeEntry(history.reviewBillingMonth(entry, month), true)}
        onSaveCategory={async (entry, categoryId) => {
          setCategoryReviewed(false);
          const saved = await changeEntry(history.setTransactionCategory(entry, categoryId));
          if (reviewingCategories && saved) setCategoryReviewed(true);
        }}
        onConfirmDelete={confirmDelete}
      />
    </Stack>
  );
}
