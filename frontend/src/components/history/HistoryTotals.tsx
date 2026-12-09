import { Box, Paper, Stack, Typography } from '@mui/material';

import { eoraTokens } from '../../theme/eoraTokens';
import { panelFrame } from '../../theme/panelFrame';
import type { MonthlyHistory } from '../../types/history';
import { formatDecimalCurrency } from '../../utils/currency';

type HistoryTotalsProps = Pick<MonthlyHistory, 'incomeDecimal' | 'expenseDecimal' | 'netMovementDecimal'>;

export function HistoryTotals({ incomeDecimal, expenseDecimal, netMovementDecimal }: HistoryTotalsProps) {
  const totals = [
    { label: 'Receitas', amount: incomeDecimal, color: 'success.main' },
    { label: 'Despesas', amount: expenseDecimal, color: eoraTokens.summary.expenseInk },
    { label: 'Movimentação líquida', amount: netMovementDecimal, color: 'text.primary' },
  ];

  return (
    <Paper
      component="section"
      aria-labelledby="history-totals-heading"
      variant="outlined"
      sx={(theme) => ({ ...panelFrame(theme), p: 3 })}
    >
      <Typography
        id="history-totals-heading"
        component="h3"
        variant="button"
        sx={{ display: 'block', pb: 2, borderBottom: eoraTokens.ledger.headerRule, borderColor: 'text.primary' }}
      >
        Totais do mês
      </Typography>
      <Box component="dl" sx={{ m: 0 }}>
        {totals.map(({ label, amount, color }) => (
          <Stack
            key={label}
            direction="row"
            sx={{ flexWrap: 'wrap', justifyContent: 'space-between', alignItems: 'baseline', columnGap: 3, pt: 2 }}
          >
            <Typography component="dt">{label}</Typography>
            <Typography component="dd" variant="amount" color={color} sx={{ m: 0, overflowWrap: 'anywhere' }}>
              {formatDecimalCurrency(amount)}
            </Typography>
          </Stack>
        ))}
      </Box>
    </Paper>
  );
}
