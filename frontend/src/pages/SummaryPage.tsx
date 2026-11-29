import { Alert, Box, Button, CircularProgress, Link, Paper, Stack, TextField, Typography } from '@mui/material';
import type { ReactNode } from 'react';
import { Link as RouterLink, useSearchParams } from 'react-router-dom';

import { useMonthlySummary } from '../hooks/useMonthlySummary';
import { eoraTokens } from '../theme/eoraTokens';
import { uncategorizedLabel } from '../types/history';
import type { MonthlySummary } from '../types/monthlySummary';
import { isCalendarMonth, todayInFortaleza } from '../utils/calendar';
import { formatDecimalCurrency } from '../utils/currency';
import { historyLink } from '../utils/historyLinks';

const ledgerLinkSx = {
  display: 'inline-flex',
  alignItems: 'center',
  minHeight: eoraTokens.touchTarget,
  overflowWrap: 'anywhere',
};

const monthFormatter = new Intl.DateTimeFormat('pt-BR', {
  month: 'long',
  year: 'numeric',
  timeZone: 'UTC',
});

function monthLabel(month: string) {
  return monthFormatter.format(new Date(`${month.slice(0, 7)}-01T00:00:00Z`));
}

function Panel({ id, title, children }: { id: string; title: string; children: ReactNode }) {
  return (
    <Paper
      component="section"
      aria-labelledby={id}
      variant="outlined"
      sx={(theme) => ({
        minWidth: 0,
        p: { xs: 4, sm: 5 },
        borderColor: 'text.primary',
        borderWidth: eoraTokens.summary.frameWidth,
        boxShadow: `0 0 0 ${eoraTokens.summary.frameInset} ${theme.palette.background.paper}, 0 0 0 ${eoraTokens.summary.frameOuter} ${theme.palette.text.primary}`,
      })}
    >
      <Typography
        component="h2"
        variant="button"
        id={id}
        sx={{ display: 'block', mb: 3, pb: 2, borderBottom: eoraTokens.summary.panelRule, borderColor: 'text.primary' }}
      >
        {title}
      </Typography>
      {children}
    </Paper>
  );
}

function SummaryTotals({ data }: { data: MonthlySummary }) {
  const rows = [
    { label: 'Receitas', amount: data.incomeDecimal, color: 'success.main', symbol: '▲' },
    { label: 'Despesas', amount: data.expenseDecimal, color: eoraTokens.summary.expenseInk, symbol: '▼' },
    { label: 'Movimentação líquida do mês', amount: data.netMovementDecimal, color: 'text.primary' },
  ];

  return (
    <Panel id="summary-totals" title="Totais do mês">
      <Stack component="dl" spacing={2} sx={{ m: 0 }}>
        {rows.map(({ label, amount, color, symbol }) => (
          <Stack
            key={label}
            direction="row"
            sx={{ gap: 2, flexWrap: 'wrap', alignItems: 'baseline', justifyContent: 'space-between' }}
          >
            <Typography component="dt">
              {label === 'Despesas' ? (
                <Link component={RouterLink} to={historyLink(data.month.slice(0, 7), true)} sx={ledgerLinkSx}>
                  {label}
                </Link>
              ) : (
                label
              )}
            </Typography>
            <Box
              aria-hidden="true"
              sx={{ flex: 1, minWidth: 8, borderBottom: eoraTokens.summary.guideRule, borderColor: 'text.secondary' }}
            />
            <Typography component="dd" variant="amount" sx={{ color, m: 0, overflowWrap: 'anywhere' }}>
              {symbol && (
                <Box component="span" aria-hidden="true">
                  {symbol}{' '}
                </Box>
              )}
              {formatDecimalCurrency(amount)}
            </Typography>
          </Stack>
        ))}
      </Stack>
    </Panel>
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
    <Panel id="summary-categories" title="Despesas por categoria">
      {total === 0n ? (
        <Typography color="text.secondary">Sem despesas no mês.</Typography>
      ) : (
        <Stack component="ul" spacing={3} sx={{ p: 0, m: 0, listStyle: 'none' }}>
          {rows.map(({ categoryId, categoryName, expenseDecimal, cents: value }) => {
            const share = Number((value * 100n + total / 2n) / total);

            return (
              <Box component="li" key={categoryId ?? 'uncategorized'} sx={{ minWidth: 0 }}>
                <Stack
                  direction="row"
                  sx={{ justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', columnGap: 3 }}
                >
                  <Link
                    component={RouterLink}
                    to={historyLink(data.month.slice(0, 7), true, categoryId ?? 'uncategorized')}
                    sx={ledgerLinkSx}
                  >
                    {categoryName}
                  </Link>
                  <Typography variant="amount" sx={{ overflowWrap: 'anywhere' }}>
                    {formatDecimalCurrency(expenseDecimal)}
                  </Typography>
                </Stack>
                <Stack direction="row" sx={{ gap: 3, alignItems: 'center' }}>
                  <Box
                    aria-hidden="true"
                    sx={{ height: eoraTokens.summary.shareBarHeight, flex: 1, bgcolor: 'divider' }}
                  >
                    <Box
                      sx={{
                        height: '100%',
                        width: `${share}%`,
                        backgroundImage:
                          eoraTokens.ledger.categoryHatches[
                            (categoryId ?? 0) % eoraTokens.ledger.categoryHatches.length
                          ],
                      }}
                    />
                  </Box>
                  <Typography variant="body2" color="text.secondary">
                    {share}%
                  </Typography>
                </Stack>
              </Box>
            );
          })}
        </Stack>
      )}
    </Panel>
  );
}

function SpendingIncreases({ comparison, month }: Pick<MonthlySummary, 'comparison' | 'month'>) {
  return (
    <Panel id="summary-increases" title="Maiores altas de gastos">
      {comparison === null ? (
        <Typography color="text.secondary">Sem dados para comparar com o mês anterior.</Typography>
      ) : (
        <>
          <Typography color="text.secondary" sx={{ mb: 2 }}>
            Em relação a {monthLabel(comparison.previousMonth)}
          </Typography>
          {comparison.largestIncreases.length === 0 ? (
            <Typography>Nenhuma categoria teve aumento.</Typography>
          ) : (
            <Stack component="ol" spacing={3} sx={{ p: 0, m: 0, listStyle: 'none' }}>
              {comparison.largestIncreases.map((category) => (
                <Stack
                  key={category.categoryId}
                  component="li"
                  direction="row"
                  sx={{
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    flexWrap: 'wrap',
                    gap: 2,
                    overflowWrap: 'anywhere',
                  }}
                >
                  <Link
                    component={RouterLink}
                    to={historyLink(month.slice(0, 7), true, category.categoryId)}
                    sx={ledgerLinkSx}
                  >
                    {category.categoryName}
                  </Link>
                  <Typography variant="amount" sx={{ color: eoraTokens.summary.expenseInk }}>
                    +{formatDecimalCurrency(category.changeDecimal)}
                  </Typography>
                </Stack>
              ))}
            </Stack>
          )}
        </>
      )}
    </Panel>
  );
}

export function SummaryPage() {
  const [search, setSearch] = useSearchParams();
  const requestedMonth = search.get('month');
  const month = isCalendarMonth(requestedMonth) ? requestedMonth : todayInFortaleza().slice(0, 7);
  const { result, retry } = useMonthlySummary(month);

  return (
    <Stack spacing={6} sx={{ px: 2 }}>
      <Stack
        direction={{ xs: 'column', md: 'row' }}
        sx={{ gap: 4, alignItems: { md: 'center' }, justifyContent: 'space-between' }}
      >
        <Typography component="h1" variant="h1">
          Balanço de {monthLabel(month)}
        </Typography>
        <Stack direction="row" sx={{ alignItems: 'center', flexWrap: 'wrap', gap: 4 }}>
          <TextField
            label="Mês"
            type="month"
            slotProps={{ inputLabel: { shrink: true } }}
            value={month}
            onChange={({ target: { value } }) => {
              if (isCalendarMonth(value)) setSearch({ month: value });
            }}
            sx={{ maxWidth: '100%', '& input': { colorScheme: 'dark' } }}
          />
          <Button component={RouterLink} to={historyLink(month)} variant="outlined">
            Ver Livro-caixa do mês
          </Button>
        </Stack>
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
          {result.data.incomeDecimal === '0.00' && result.data.expenseDecimal === '0.00' && (
            <Alert severity="info">Nenhuma receita ou despesa neste mês.</Alert>
          )}
          <Box
            sx={{
              display: 'grid',
              gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: 'minmax(0, 3fr) minmax(0, 2fr)' },
              alignItems: 'start',
              gap: 6,
            }}
          >
            <Stack spacing={6}>
              <SummaryTotals data={result.data} />
              <SpendingByCategory data={result.data} />
            </Stack>
            <SpendingIncreases comparison={result.data.comparison} month={result.data.month} />
          </Box>
        </>
      )}
    </Stack>
  );
}
