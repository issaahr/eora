import { Dialog, DialogContent, DialogTitle } from '@mui/material';

import type {
  Account,
  AccountKind,
  AccountTransaction,
  Category,
  ManualTransactionKind,
  ManualTransactionRequest,
  ManualTransferRequest,
} from '../../types/history';
import { manualKindByType, manualTransactionLabels } from '../../types/history';
import { BillingMonthForm } from '../common/BillingMonthForm';
import { ConfirmDialog } from '../common/ConfirmDialog';
import { CreateCategoryDialog } from './CreateCategoryDialog';
import { ManualAccountDialog } from './ManualAccountDialog';
import { ManualTransactionDialog } from './ManualTransactionDialog';
import { TransactionCategoryDialog } from './TransactionCategoryDialog';

export type LedgerDialog =
  | { type: 'create-entry' }
  | { type: 'create-account' }
  | { type: 'create-category' }
  | { type: 'classify-entry'; entry: AccountTransaction }
  | { type: 'edit-entry'; entry: AccountTransaction }
  | { type: 'review-billing-month'; entry: AccountTransaction }
  | { type: 'delete-entry'; entry: AccountTransaction };

interface HistoryDialogsProps {
  dialog: LedgerDialog | null;
  accounts: Account[];
  categories: Category[];
  defaultAccountId: number | null;
  defaultDate: string;
  editConflict: string;
  deleteError: boolean;
  isDeleting: boolean;
  onClose(): void;
  onCreateAccount(name: string, kind: AccountKind): Promise<void>;
  onCreateCategory(name: string): Promise<void>;
  onSaveEntry(kind: ManualTransactionKind, entry: ManualTransactionRequest | ManualTransferRequest): Promise<void>;
  onReviewBillingMonth(entry: AccountTransaction, month: string): Promise<boolean>;
  onSaveCategory(entry: AccountTransaction, categoryId: number | null): Promise<void>;
  onConfirmDelete(): Promise<void>;
}

export function HistoryDialogs({
  dialog,
  accounts,
  categories,
  defaultAccountId,
  defaultDate,
  editConflict,
  deleteError,
  isDeleting,
  onClose,
  onCreateAccount,
  onCreateCategory,
  onSaveEntry,
  onReviewBillingMonth,
  onSaveCategory,
  onConfirmDelete,
}: HistoryDialogsProps) {
  const editingEntry = dialog?.type === 'edit-entry' ? dialog.entry : null;
  const pendingDelete = dialog?.type === 'delete-entry' ? dialog.entry : null;
  const entryToDelete = pendingDelete ? manualTransactionLabels[manualKindByType[pendingDelete.type]] : '';
  const visibilityAction = pendingDelete?.isImported ? (pendingDelete.isStricken ? 'Restaurar' : 'Riscar') : undefined;
  return (
    <>
      {dialog?.type === 'create-account' && <ManualAccountDialog onCreate={onCreateAccount} onClose={onClose} />}
      {dialog?.type === 'review-billing-month' && (
        <Dialog open onClose={onClose} aria-labelledby="billing-month-title" fullWidth maxWidth="xs">
          <DialogTitle id="billing-month-title">Mês da fatura</DialogTitle>
          <DialogContent>
            <BillingMonthForm
              month={
                dialog.entry.reviewedBillingMonth ?? dialog.entry.billingDueDate ?? dialog.entry.billingForecastMonth
              }
              purchaseDate={dialog.entry.transactionDate}
              onCancel={onClose}
              onSave={async (month) => {
                await onReviewBillingMonth(dialog.entry, month);
              }}
            />
          </DialogContent>
        </Dialog>
      )}
      {dialog?.type === 'create-category' && (
        <CreateCategoryDialog
          onClose={onClose}
          onCreate={async (name) => {
            await onCreateCategory(name);
          }}
        />
      )}
      {dialog?.type === 'classify-entry' && (
        <TransactionCategoryDialog
          transaction={dialog.entry}
          categories={categories}
          onClose={onClose}
          onSave={async (categoryId) => {
            await onSaveCategory(dialog.entry, categoryId);
          }}
        />
      )}
      {(dialog?.type === 'create-entry' || dialog?.type === 'edit-entry') && (
        <ManualTransactionDialog
          accounts={accounts}
          defaultAccountId={defaultAccountId}
          defaultDate={defaultDate}
          transaction={editingEntry}
          conflict={editingEntry ? editConflict : undefined}
          onSave={onSaveEntry}
          onClose={onClose}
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
          onConfirm={() => void onConfirmDelete()}
          onCancel={onClose}
        />
      )}
    </>
  );
}
