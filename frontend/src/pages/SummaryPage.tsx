import { Alert, Box, Button, CircularProgress, Link, Paper, Stack, Typography } from '@mui/material';
import type { ReactNode } from 'react';
import { Link as RouterLink, useSearchParams } from 'react-router-dom';

import { SummaryMonthControls } from '../components/summary/SummaryMonthControls';
import { useMonthlySummary } from '../hooks/useMonthlySummary';
import { eoraTokens } from '../theme/eoraTokens';
import { uncategorizedLabel } from '../types/history';
import type { MonthlySummary } from '../types/monthlySummary';
import { isCalendarMonth, monthLabel, todayInFortaleza } from '../utils/calendar';
import { formatDecimalCurrency } from '../utils/currency';
import { historyLink } from '../utils/historyLinks';

const ledgerLinkSx = {
  display: 'inline-flex',
  alignItems: 'center',
  minHeight: eoraTokens.touchTarget,
  overflowWrap: 'anywhere',
};
const sectionRule = {
  borderBottom: eoraTokens.summary.panelRule,
  borderColor: 'text.primary',
};

function SummaryPanel({ labelledBy, children }: { labelledBy: string; children: ReactNode }) {
  return (
    <Paper
      component="section"
      aria-labelledby={labelledBy}
      variant="outlined"
      sx={(theme) => ({
        minWidth: 0,
        p: { xs: 4, sm: 7, lg: 8 },
        borderColor: 'text.primary',
        borderWidth: eoraTokens.summary.frameWidth,
        boxShadow: `0 0 0 ${eoraTokens.summary.frameInset} ${theme.palette.background.paper}, 0 0 0 ${eoraTokens.summary.frameOuter} ${theme.palette.text.primary}`,
      })}
    >
      {children}
    </Paper>
  );
}

function SummaryTotals({ data }: { data: MonthlySummary }) {
  const rows = [
    { label: 'Entradas', amount: data.incomeDecimal, color: 'success.main', symbol: '▲' },
    { label: 'Saídas', amount: data.expenseDecimal, color: eoraTokens.summary.expenseInk, symbol: '▼' },
    { label: 'Saldo do período', amount: data.netMovementDecimal, color: 'text.primary' },
  ];

  return (
    <Box component="section" aria-label="Totais do mês">
      <Stack component="dl" spacing={2} sx={{ m: 0 }}>
        {rows.map(({ label, amount, color, symbol }) => (
          <Box
            key={label}
            sx={{
              display: 'flex',
              gap: 2,
              flexWrap: 'wrap',
              alignItems: 'baseline',
              fontWeight: symbol ? undefined : 700,
            }}
          >
            <Typography
              component="dt"
              sx={{
                fontWeight: 'inherit',
                fontSize: { sm: symbol ? eoraTokens.summary.totalSize : eoraTokens.summary.balanceSize },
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
                fontSize: { sm: symbol ? eoraTokens.summary.totalSize : eoraTokens.summary.balanceSize },
                overflowWrap: 'anywhere',
              }}
            >
              {symbol && (
                <Box component="span" aria-hidden="true">
                  {symbol}{' '}
                </Box>
              )}
              {formatDecimalCurrency(amount)}
            </Typography>
          </Box>
        ))}
      </Stack>
    </Box>
  );
}

function cents(amount: string) {
  return BigInt(amount.replace('.', ''));
}

function SpendingByCategory({ data }: { data: MonthlySummary }) {
  const total = cents(data.expenseDecimal);
  const ranked = data.categories
    .map((category) => ({ ...category, cents: cents(category.expenseDecimal) }))
    .sort((a, b) => (a.cents === b.cents ? a.categoryId - b.categoryId : a.cents > b.cents ? -1 : 1));
  const rows = [
    ...ranked,
    {
      categoryId: null,
      categoryName: uncategorizedLabel,
      expenseDecimal: data.uncategorizedExpenseDecimal,
      cents: cents(data.uncategorizedExpenseDecimal),
    },
  ];

  return (
    <Box component="section" aria-labelledby="summary-categories">
      <Typography
        component="h2"
        variant="button"
        id="summary-categories"
        sx={{ display: 'block', mb: 2, pb: 2, ...sectionRule }}
      >
        Saídas por categoria
      </Typography>
      <Stack component="ul" spacing={{ xs: 2, sm: 1 }} sx={{ p: 0, m: 0, listStyle: 'none' }}>
        {rows.map(({ categoryId, categoryName, expenseDecimal, cents: value }, index) => {
          const share = Number((value * 100n + total / 2n) / total);
          const barWidth = Number((value * 10000n) / total) / 100;

          return (
            <Box
              component="li"
              key={categoryId ?? 'uncategorized'}
              sx={{
                display: 'grid',
                gridTemplateAreas: { xs: '"name amount amount" "bar bar share"', sm: '"name bar share amount"' },
                gridTemplateColumns: {
                  xs: 'minmax(0, 3fr) minmax(0, 2fr) 4ch',
                  sm: 'minmax(0, 1fr) minmax(3rem, 2fr) 4ch minmax(0, 1fr)',
                },
                alignItems: 'center',
                columnGap: 3,
                minWidth: 0,
              }}
            >
              <Link
                component={RouterLink}
                to={historyLink(data.month.slice(0, 7), true, categoryId ?? 'uncategorized')}
                color="text.primary"
                variant="button"
                sx={{
                  ...ledgerLinkSx,
                  gridArea: 'name',
                  lineHeight: eoraTokens.typography.bodyLineHeight,
                  minHeight: { xs: eoraTokens.touchTarget, sm: eoraTokens.summary.categoryLinkHeight },
                }}
              >
                {categoryName}
              </Link>
              <Box
                aria-hidden="true"
                sx={{
                  gridArea: 'bar',
                  height: eoraTokens.summary.shareBarHeight,
                  border: 1,
                  borderColor: 'text.primary',
                }}
              >
                <Box
                  sx={{
                    height: '100%',
                    width: `${barWidth}%`,
                    bgcolor: index === 0 ? 'primary.main' : undefined,
                    color: index === 0 ? 'background.paper' : 'text.primary',
                    backgroundImage:
                      eoraTokens.ledger.categoryHatches[(categoryId ?? 0) % eoraTokens.ledger.categoryHatches.length],
                  }}
                />
              </Box>
              <Typography variant="amount" sx={{ gridArea: 'share', textAlign: 'right' }}>
                {share}%
              </Typography>
              <Typography variant="amount" sx={{ gridArea: 'amount', textAlign: 'right', overflowWrap: 'anywhere' }}>
                {formatDecimalCurrency(expenseDecimal)}
              </Typography>
            </Box>
          );
        })}
      </Stack>
    </Box>
  );
}

function SpendingIncreases({
  comparison,
  month,
}: {
  comparison: NonNullable<MonthlySummary['comparison']>;
  month: string;
}) {
  return (
    <SummaryPanel labelledBy="summary-increases">
      <Typography
        component="h2"
        variant="button"
        id="summary-increases"
        sx={{ display: 'block', mb: 3, pb: 2, ...sectionRule }}
      >
        Maiores altas de gastos
      </Typography>
      <Typography color="text.secondary" sx={{ mb: 2 }}>
        Em relação a {monthLabel(comparison.previousMonth)}
      </Typography>
      {comparison.largestIncreases.length === 0 ? (
        <Typography>Nenhuma categoria teve aumento.</Typography>
      ) : (
        <Stack component="ol" spacing={2} sx={{ p: 0, m: 0, listStyle: 'none' }}>
          {comparison.largestIncreases.map((category) => (
            <Stack
              key={category.categoryId}
              component="li"
              direction="row"
              sx={{ justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 2 }}
            >
              <Link component={RouterLink} to={historyLink(month, true, category.categoryId)} sx={ledgerLinkSx}>
                {category.categoryName}
              </Link>
              <Typography variant="amount" sx={{ color: eoraTokens.summary.expenseInk, overflowWrap: 'anywhere' }}>
                +{formatDecimalCurrency(category.changeDecimal)}
              </Typography>
            </Stack>
          ))}
        </Stack>
      )}
    </SummaryPanel>
  );
}

export function SummaryPage() {
  const [search, setSearch] = useSearchParams();
  const requestedMonth = search.get('month');
  const currentMonth = todayInFortaleza().slice(0, 7);
  const month = isCalendarMonth(requestedMonth) ? requestedMonth : currentMonth;
  const { result, retry } = useMonthlySummary(month);
  const comparison = result.status === 'ready' ? result.data.comparison : null;

  return (
    <Box
      sx={{
        display: 'grid',
        gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: eoraTokens.summary.columns },
        alignItems: 'start',
        gap: 7,
      }}
    >
      <SummaryPanel labelledBy="summary-title">
        <Stack spacing={4}>
          <Stack
            component="header"
            direction={{ xs: 'column', sm: 'row' }}
            sx={{ gap: 1, alignItems: { sm: 'center' }, justifyContent: 'space-between', pb: 2, ...sectionRule }}
          >
            <Typography component="h1" variant="h1" id="summary-title">
              Balanço de {monthLabel(month, month.slice(0, 4) !== currentMonth.slice(0, 4))}
            </Typography>
            <SummaryMonthControls
              month={month}
              onChange={(value) => {
                if (value !== month) setSearch({ month: value });
              }}
            />
          </Stack>
          {result.status === 'loading' && (
            <Stack role="status" direction="row" sx={{ alignItems: 'center', gap: 3 }}>
              <CircularProgress size={20} aria-hidden="true" />
              <Typography>Carregando resumo do mês…</Typography>
            </Stack>
          )}
          {result.status === 'error' && (
            <Alert severity="error" action={<Button onClick={retry}>Tentar novamente</Button>}>
              Não foi possível carregar o resumo do mês.
            </Alert>
          )}
          {result.status === 'ready' && (
            <>
              <SummaryTotals data={result.data} />
              {cents(result.data.expenseDecimal) > 0n && <SpendingByCategory data={result.data} />}
            </>
          )}
          <Box component="footer">
            <Link component={RouterLink} to={historyLink(month)} color="text.secondary" sx={ledgerLinkSx}>
              Ver Livro-caixa do mês
            </Link>
          </Box>
        </Stack>
      </SummaryPanel>
      {comparison && <SpendingIncreases comparison={comparison} month={month} />}
    </Box>
  );
}
