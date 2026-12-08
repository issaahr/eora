import {
  Box,
  Button,
  ListSubheader,
  Menu,
  MenuItem,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Typography,
} from '@mui/material';
import { useState } from 'react';

import { eoraTokens } from '../../theme/eoraTokens';
import type { AccountTransaction } from '../../types/history';
import { categoryLabel, uncategorizedLabel } from '../../types/history';
import { TransactionType, transactionTypeLabels } from '../../types/transaction';
import { forecastEvidenceLabels } from '../../utils/billingMonth';
import { monthLabel } from '../../utils/calendar';
import { formatDecimalCurrency } from '../../utils/currency';

interface HistoryEntriesProps {
  desktop: boolean;
  transactions: AccountTransaction[];
  hasClassificationFilters: boolean;
  reviewingCategories: boolean;
  editDisabled: boolean;
  categoryActionsDisabled: boolean;
  onClassify(transaction: AccountTransaction): void;
  onEdit(transaction: AccountTransaction): void;
  onDelete(transaction: AccountTransaction): void;
  onReviewBillingMonth(transaction: AccountTransaction): void;
}

type EntryActionsProps = Pick<HistoryEntriesProps, 'editDisabled' | 'onEdit' | 'onDelete' | 'onReviewBillingMonth'> & {
  transaction: AccountTransaction;
};

type EntryCategoryProps = Pick<
  HistoryEntriesProps,
  'categoryActionsDisabled' | 'onClassify' | 'reviewingCategories'
> & {
  transaction: AccountTransaction;
};

function EntryCategory({ transaction, categoryActionsDisabled, onClassify, reviewingCategories }: EntryCategoryProps) {
  const categoryName = transaction.categoryName;
  const label =
    categoryName === null
      ? uncategorizedLabel
      : reviewingCategories
        ? 'Sugestão · ' + categoryName
        : categoryLabel(categoryName);
  const { categoryHatches, categorySwatchSize } = eoraTokens.ledger;

  return (
    <Button
      size="small"
      color="inherit"
      aria-label={label + ' · Classificar ' + transaction.description}
      aria-haspopup="dialog"
      disabled={categoryActionsDisabled || transaction.isStricken}
      onClick={() => onClassify(transaction)}
      sx={{
        justifyContent: 'flex-start',
        minWidth: 0,
        maxWidth: '100%',
        gap: 2,
        typography: 'body2',
        textAlign: 'left',
        textTransform: 'none',
      }}
    >
      {transaction.categoryId !== null && (
        <Box
          component="span"
          aria-hidden="true"
          sx={{
            width: categorySwatchSize,
            height: categorySwatchSize,
            flexShrink: 0,
            border: 1,
            backgroundImage: categoryHatches[transaction.categoryId % categoryHatches.length],
          }}
        />
      )}
      <Box component="span" sx={{ overflowWrap: 'anywhere' }}>
        {reviewingCategories ? label : (categoryName ?? uncategorizedLabel)}
      </Box>
    </Button>
  );
}

interface LedgerAction {
  label: string;
  symbol?: string;
  disabled?: boolean;
  run(): void;
}

function entryActions({
  transaction,
  editDisabled,
  onEdit,
  onDelete,
  onReviewBillingMonth,
}: EntryActionsProps): LedgerAction[] {
  if (transaction.isStricken) return [{ label: 'Restaurar', run: () => onDelete(transaction) }];
  const actions: LedgerAction[] = [];
  if (transaction.canReviewBillingMonth) {
    actions.push({ label: 'Alterar ou confirmar mês', run: () => onReviewBillingMonth(transaction) });
  }
  if (
    transaction.isImported ||
    transaction.isManualExpense ||
    transaction.isManualIncome ||
    transaction.isManualTransfer
  ) {
    actions.push(
      { label: 'Editar', symbol: '✎', disabled: editDisabled, run: () => onEdit(transaction) },
      { label: transaction.isImported ? 'Riscar' : 'Excluir', symbol: '×', run: () => onDelete(transaction) },
    );
  }
  return actions;
}

function EntryActions(props: EntryActionsProps) {
  return (
    <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: 'wrap', justifyContent: 'flex-end' }}>
      {entryActions(props).map((action) => (
        <Button
          key={action.label}
          size="small"
          variant={action.symbol ? 'outlined' : 'text'}
          title={action.label}
          aria-label={
            action.symbol || props.transaction.isStricken
              ? action.label + ' ' + props.transaction.description
              : undefined
          }
          aria-haspopup="dialog"
          disabled={action.disabled}
          sx={{ minWidth: eoraTokens.touchTarget, px: 1 }}
          onClick={action.run}
        >
          {action.symbol ?? action.label}
        </Button>
      ))}
    </Stack>
  );
}

function accountLabel(transaction: AccountTransaction) {
  return transaction.destinationAccountName
    ? transaction.accountName + ' → ' + transaction.destinationAccountName
    : transaction.accountName;
}

function EntryDate({ date, short = false }: { date: string; short?: boolean }) {
  const [year, month, day] = date.split('-');
  return (
    <Typography component="time" dateTime={date} variant="body2" color="text.secondary" sx={{ whiteSpace: 'nowrap' }}>
      {short ? day + '/' + month : day + '/' + month + '/' + year}
    </Typography>
  );
}

function BillingDate({ date }: { date: string }) {
  return (
    <Typography component="div" variant="body2" color="text.secondary">
      Fatura de <EntryDate date={date} />
    </Typography>
  );
}

function BillingStatus({ transaction }: { transaction: AccountTransaction }) {
  if (transaction.reviewedBillingMonth)
    return (
      <Typography color="text.secondary">
        Mês confirmado · {monthLabel(transaction.reviewedBillingMonth.slice(0, 7))}
      </Typography>
    );
  if (transaction.billingDueDate) return <BillingDate date={transaction.billingDueDate} />;
  if (transaction.billingForecastMonth)
    return (
      <Typography color="warning.main">
        Mês estimado · {monthLabel(transaction.billingForecastMonth.slice(0, 7))}
        {transaction.billingForecastEvidence && ` · ${forecastEvidenceLabels[transaction.billingForecastEvidence]}`}
      </Typography>
    );
  return transaction.isBillingPending ? <Typography color="warning.main">Fatura pendente</Typography> : null;
}

function EntryAmount({ transaction }: { transaction: AccountTransaction }) {
  const isIncome = transaction.type === TransactionType.Income;
  const isExpense = transaction.type === TransactionType.Expense;

  return (
    <Typography
      component="span"
      variant="amount"
      color={isIncome ? 'success.main' : isExpense ? eoraTokens.summary.expenseInk : 'text.primary'}
      sx={{ display: 'inline-block', overflowWrap: 'anywhere', maxWidth: '100%' }}
    >
      {isIncome && <span aria-hidden="true">▲ +</span>}
      {isExpense && <span aria-hidden="true">▼ −</span>}
      {formatDecimalCurrency(transaction.amountDecimal)}
    </Typography>
  );
}

export function HistoryEntries({
  desktop,
  transactions,
  hasClassificationFilters,
  reviewingCategories,
  categoryActionsDisabled,
  onClassify,
  ...actions
}: HistoryEntriesProps) {
  const [menu, setMenu] = useState<{ anchor: HTMLButtonElement; id: number } | null>(null);
  const selected = menu && transactions.find((entry) => entry.id === menu.id);
  if (transactions.length === 0) {
    const historyEmpty = hasClassificationFilters
      ? 'Nenhum lançamento com estes filtros.'
      : 'Nenhum lançamento neste mês.';
    return (
      <Typography role="status" color="text.secondary">
        {reviewingCategories ? 'Nenhuma classificação pendente neste mês.' : historyEmpty}
      </Typography>
    );
  }

  if (!desktop) {
    return (
      <>
        <Paper
          component="ul"
          role="list"
          variant="outlined"
          aria-label="Lançamentos do mês"
          sx={{ listStyle: 'none', m: 0, p: 0, borderColor: 'text.primary' }}
        >
          {transactions.map((transaction) => (
            <Box
              key={transaction.id}
              component="li"
              sx={{
                display: 'grid',
                gridTemplateColumns: `minmax(0, 1fr) fit-content(${eoraTokens.ledger.mobileAmountWidth}) auto`,
                alignItems: 'center',
                columnGap: 1,
                px: 2,
                py: 1,
                '& + &': { borderTop: 1, borderColor: 'divider' },
              }}
            >
              <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
                <Typography>
                  <EntryDate date={transaction.transactionDate} short /> <span>{transaction.description}</span>
                </Typography>
                <EntryCategory
                  transaction={transaction}
                  categoryActionsDisabled={categoryActionsDisabled}
                  reviewingCategories={reviewingCategories}
                  onClassify={onClassify}
                />
                {transaction.type === TransactionType.Transfer && (
                  <Typography variant="body2">Transferência · {accountLabel(transaction)}</Typography>
                )}
                <BillingStatus transaction={transaction} />
              </Box>
              <Box sx={{ minWidth: 0, textAlign: 'right' }}>
                <EntryAmount transaction={transaction} />
              </Box>
              <Button
                variant="outlined"
                aria-label={'Opções de ' + transaction.description}
                aria-haspopup="menu"
                aria-expanded={menu?.id === transaction.id}
                sx={{ minWidth: eoraTokens.touchTarget, minHeight: eoraTokens.touchTarget, px: 1 }}
                onClick={(event) => setMenu({ anchor: event.currentTarget, id: transaction.id })}
              >
                ⋮
              </Button>
            </Box>
          ))}
        </Paper>
        {menu && selected && (
          <Menu
            open
            anchorEl={menu.anchor}
            onClose={() => setMenu(null)}
            slotProps={{ list: { 'aria-label': 'Opções de ' + selected.description } }}
          >
            <ListSubheader sx={{ whiteSpace: 'normal', overflowWrap: 'anywhere' }}>
              {transactionTypeLabels[selected.type]} · {accountLabel(selected)}
            </ListSubheader>
            {entryActions({ transaction: selected, ...actions }).map((action) => (
              <MenuItem
                key={action.label}
                disabled={action.disabled}
                onClick={() => {
                  menu.anchor.focus();
                  setMenu(null);
                  action.run();
                }}
              >
                {action.label}
              </MenuItem>
            ))}
            <MenuItem onClick={() => setMenu(null)}>Fechar</MenuItem>
          </Menu>
        )}
      </>
    );
  }

  return (
    <TableContainer component={Paper} variant="outlined" sx={{ borderColor: 'text.primary' }}>
      <Table
        aria-label="Lançamentos do mês"
        size="small"
        sx={{
          '& .MuiTableCell-root': { px: 2, py: 1, overflowWrap: 'anywhere' },
          '& td:last-child': { width: '7rem' },
        }}
      >
        <TableHead
          sx={{
            '& .MuiTableCell-root': {
              typography: 'button',
              whiteSpace: 'nowrap',
              borderBottom: eoraTokens.ledger.headerRule,
              borderColor: 'text.primary',
            },
          }}
        >
          <TableRow>
            <TableCell scope="col">Data</TableCell>
            <TableCell scope="col">Descrição</TableCell>
            <TableCell scope="col">Categoria</TableCell>
            <TableCell scope="col" align="right">
              Entradas
            </TableCell>
            <TableCell scope="col" align="right">
              Saídas
            </TableCell>
            <TableCell scope="col" align="right">
              Ações
            </TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {transactions.map((transaction) => (
            <TableRow key={transaction.id} sx={{ '&:last-child td': { borderBottom: 0 } }}>
              <TableCell>
                <EntryDate date={transaction.transactionDate} />
              </TableCell>
              <TableCell>
                <Typography>{transaction.description}</Typography>
                <Typography variant="body2" color="text.secondary">
                  {accountLabel(transaction)}
                </Typography>
                <BillingStatus transaction={transaction} />
                {transaction.type === TransactionType.Transfer && (
                  <Typography component="div" variant="body2" color="text.secondary">
                    Transferência · <EntryAmount transaction={transaction} />
                  </Typography>
                )}
              </TableCell>
              <TableCell>
                <EntryCategory
                  transaction={transaction}
                  categoryActionsDisabled={categoryActionsDisabled}
                  reviewingCategories={reviewingCategories}
                  onClassify={onClassify}
                />
              </TableCell>
              <TableCell align="right">
                {transaction.type === TransactionType.Income && <EntryAmount transaction={transaction} />}
              </TableCell>
              <TableCell align="right">
                {transaction.type === TransactionType.Expense && <EntryAmount transaction={transaction} />}
              </TableCell>
              <TableCell align="right">
                <EntryActions transaction={transaction} {...actions} />
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
