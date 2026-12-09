import { Typography } from '@mui/material';

import { eoraTokens } from '../../theme/eoraTokens';
import type { AccountTransaction } from '../../types/history';
import { TransactionType } from '../../types/transaction';
import { formatDecimalCurrency } from '../../utils/currency';

export function EntryAmount({ transaction }: { transaction: AccountTransaction }) {
  const isIncome = transaction.type === TransactionType.Income;
  const isExpense = transaction.type === TransactionType.Expense;

  return (
    <Typography
      component="span"
      variant="amount"
      sx={{
        color: isIncome ? 'success.main' : isExpense ? eoraTokens.summary.expenseInk : 'text.primary',
        display: 'inline-block',
        overflowWrap: 'anywhere',
        maxWidth: '100%',
      }}
    >
      {isIncome && <span aria-hidden="true">▲ +</span>}
      {isExpense && <span aria-hidden="true">▼ −</span>}
      {formatDecimalCurrency(transaction.amountDecimal)}
    </Typography>
  );
}
