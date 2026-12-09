import { Box, Stack, Typography } from '@mui/material';

import { eoraTokens } from '../../theme/eoraTokens';
import type { MonthlySummary } from '../../types/monthlySummary';
import { formatDecimalCurrency } from '../../utils/currency';

export function SummaryTotals({
  data,
  compact = false,
}: {
  compact?: boolean;
  data: Pick<MonthlySummary, 'incomeDecimal' | 'expenseDecimal' | 'netMovementDecimal'>;
}) {
  const rows = [
    { label: 'Receitas', amount: data.incomeDecimal, color: 'success.main', symbol: '▲' },
    { label: 'Despesas', amount: data.expenseDecimal, color: eoraTokens.summary.expenseInk, symbol: '▼' },
  ];

  if (compact)
    rows.push({ label: 'Saldo do período', amount: data.netMovementDecimal, color: 'text.primary', symbol: '' });

  return (
    <Box component="section" aria-label="Totais do mês">
      {!compact && (
        <>
          <Typography component="h2" variant="button">
            Movimentação líquida
          </Typography>
          <Typography
            component="p"
            variant="amount"
            sx={{ fontSize: '2rem', fontWeight: 700, mb: 2, overflowWrap: 'anywhere' }}
          >
            {formatDecimalCurrency(data.netMovementDecimal)}
          </Typography>
        </>
      )}
      <Stack component="dl" spacing={2} sx={{ m: 0 }}>
        {rows.map(({ label, amount, color, symbol }) => (
          <Box
            key={label}
            sx={{
              display: 'flex',
              gap: 2,
              flexWrap: 'wrap',
              alignItems: 'baseline',
            }}
          >
            <Typography
              component="dt"
              sx={{
                fontWeight: 'inherit',
                fontSize: { sm: eoraTokens.summary.totalSize },
              }}
            >
              {label}
            </Typography>
            <Box
              aria-hidden="true"
              sx={{ flex: 1, minWidth: 8, borderBottom: eoraTokens.summary.guideRule, borderColor: 'text.secondary' }}
            />
            <Typography
              component="dd"
              variant="amount"
              sx={{
                color,
                m: 0,
                ml: 'auto',
                textAlign: 'right',
                fontWeight: 'inherit',
                fontSize: { sm: eoraTokens.summary.totalSize },
                overflowWrap: 'anywhere',
              }}
            >
              <Box component="span" aria-hidden="true">
                {symbol}{' '}
              </Box>
              {formatDecimalCurrency(amount)}
            </Typography>
          </Box>
        ))}
      </Stack>
    </Box>
  );
}
