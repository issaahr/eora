import {
  Alert,
  Box,
  CircularProgress,
  LinearProgress,
  Link,
  Stack,
  Typography,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';

import { FramedPanel } from '../components/common/FramedPanel';
import { MonthControls } from '../components/common/MonthControls';
import { RetryButton } from '../components/common/RetryButton';
import { NewMonthBalance, PreviousMonthEntries } from '../components/summary/NewMonthSummary';
import { SummaryGoals } from '../components/summary/SummaryGoals';
import { SummaryLimits } from '../components/summary/SummaryLimits';
import { SummaryTotals } from '../components/summary/SummaryTotals';
import { useMonthlySummary } from '../hooks/useMonthlySummary';
import { useReportingMonth } from '../hooks/useReportingMonth';
import { EoraMark } from '../layout/EoraMark';
import { eoraTokens } from '../theme/eoraTokens';
import { uncategorizedLabel } from '../types/history';
import type { MonthlySummary } from '../types/monthlySummary';
import { monthLabel, offsetMonth, todayInFortaleza } from '../utils/calendar';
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

function cents(amount: string) {
  return BigInt(amount.replace('.', ''));
}

function SpendingShare({ data, compact, isNewMonth }: { data: MonthlySummary; compact: boolean; isNewMonth: boolean }) {
  const income = cents(data.incomeDecimal);
  const percent = income > 0n ? (cents(data.expenseDecimal) * 100n + income / 2n) / income : null;
  return (
    <FramedPanel labelledBy="summary-share">
      <Stack direction="row" sx={{ alignItems: 'center', gap: 3 }}>
        <Box sx={{ flexShrink: 0, alignSelf: compact ? 'flex-start' : 'center' }}>
          <EoraMark size={compact ? 84 : isNewMonth ? 176 : 120} />
        </Box>
        <Stack spacing={1} sx={{ minWidth: 0, flex: 1 }}>
          <Typography component="h2" variant="button" id="summary-share">
            Estresse da casa
          </Typography>
          {percent === null ? (
            <>
              <Typography variant="h2" component="p">
                &ndash;
              </Typography>
              <Box aria-hidden="true" sx={{ height: eoraTokens.summary.shareBarHeight, border: 1 }} />
              {isNewMonth ? (
                <Typography sx={{ fontStyle: 'italic' }}>
                  Sem dados em {monthLabel(data.month, false)} ainda.
                  <br />A gata dorme.
                </Typography>
              ) : (
                <Typography>Sem receita consolidada neste mês.</Typography>
              )}
            </>
          ) : (
            <>
              <Typography variant="h2" component="p" sx={{ overflowWrap: 'anywhere' }}>
                {percent.toLocaleString('pt-BR')}%
              </Typography>
              <LinearProgress
                aria-label="Despesas sobre receitas"
                variant="determinate"
                value={Number(percent > 100n ? 100n : percent)}
                color="inherit"
              />
              <Typography color="text.secondary" sx={{ fontStyle: 'italic' }}>
                Parcela da receita usada nas despesas.
              </Typography>
            </>
          )}
        </Stack>
      </Stack>
    </FramedPanel>
  );
}

function SpendingByCategory({ data }: { data: MonthlySummary }) {
  const total = cents(data.expenseDecimal);
  const ranked = data.categories
    .map((category) => ({ ...category, cents: cents(category.expenseDecimal) }))
    .sort((a, b) => (a.cents === b.cents ? a.categoryId - b.categoryId : a.cents > b.cents ? -1 : 1));
  const rows = [
    ...ranked,
    ...(cents(data.uncategorizedExpenseDecimal) > 0n
      ? [
          {
            categoryId: null,
            categoryName: uncategorizedLabel,
            expenseDecimal: data.uncategorizedExpenseDecimal,
            cents: cents(data.uncategorizedExpenseDecimal),
          },
        ]
      : []),
  ];

  return (
    <Box component="section" aria-labelledby="summary-categories">
      <Typography
        component="h2"
        variant="button"
        id="summary-categories"
        sx={{ display: 'block', mb: 2, pb: 2, ...sectionRule }}
      >
        Despesas por categoria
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
                gridTemplateAreas: {
                  xs: '"name amount amount" "bar bar share"',
                  sm: '"name share amount" "bar bar bar"',
                },
                gridTemplateColumns: {
                  xs: 'minmax(0, 3fr) minmax(0, 2fr) 4ch',
                  sm: 'minmax(0, 1fr) 4ch minmax(0, 1fr)',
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
                underline="hover"
                sx={{
                  ...ledgerLinkSx,
                  gridArea: 'name',
                  lineHeight: eoraTokens.typography.bodyLineHeight,
                  minHeight: { xs: eoraTokens.touchTarget, sm: eoraTokens.summary.categoryLinkHeight },
                }}
              >
                <Box
                  aria-hidden="true"
                  component="span"
                  sx={{
                    width: '1em',
                    height: '1em',
                    flexShrink: 0,
                    mr: 2,
                    border: 1,
                    backgroundImage:
                      eoraTokens.ledger.categoryHatches[index % eoraTokens.ledger.categoryHatches.length],
                  }}
                />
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
    <FramedPanel labelledBy="summary-increases">
      <Box sx={{ mb: 2, pb: 1, ...sectionRule }}>
        <Typography component="h2" variant="button" id="summary-increases" sx={{ display: 'inline' }}>
          Maiores altas de gastos
        </Typography>
        <Typography component="span" variant="body2" color="text.secondary">
          {' '}
          · em relação a {monthLabel(comparison.previousMonth)}
        </Typography>
      </Box>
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
              <Link
                component={RouterLink}
                to={historyLink(month, true, category.categoryId)}
                color="text.primary"
                underline="hover"
                sx={{ ...ledgerLinkSx, minHeight: { xs: eoraTokens.touchTarget, sm: 28 } }}
              >
                {category.categoryName}
              </Link>
              <Box
                aria-hidden="true"
                sx={{ flex: 1, borderBottom: eoraTokens.summary.guideRule, borderColor: 'text.secondary' }}
              />
              <Typography variant="amount" sx={{ color: eoraTokens.summary.expenseInk, overflowWrap: 'anywhere' }}>
                +{formatDecimalCurrency(category.changeDecimal)}
              </Typography>
            </Stack>
          ))}
        </Stack>
      )}
    </FramedPanel>
  );
}

export function SummaryPage() {
  const mobile = useMediaQuery(useTheme().breakpoints.down('sm'));
  const [compare, setCompare] = useState(true);
  const { month, setMonth } = useReportingMonth();
  const currentMonth = todayInFortaleza().slice(0, 7);
  const heading = 'Balanço de ' + monthLabel(month, month.slice(0, 4) !== currentMonth.slice(0, 4));
  const { result, retry } = useMonthlySummary(month, currentMonth);
  const isNewMonth = result.status === 'ready' && result.isNewMonth;
  const previousMonth = offsetMonth(month, -1);
  const comparison = result.status === 'ready' ? result.data.comparison : null;

  const share = result.status === 'ready' && (
    <SpendingShare data={result.data} compact={mobile} isNewMonth={isNewMonth} />
  );
  const details = (
    <>
      {result.status === 'ready' && cents(result.data.expenseDecimal) > 0n && <SpendingByCategory data={result.data} />}
      <SummaryGoals />
      <Box component="footer">
        <Link component={RouterLink} to={historyLink(month)} color="text.secondary" sx={ledgerLinkSx}>
          Ver Livro-caixa do mês
        </Link>
      </Box>
    </>
  );

  const controls = (
    <MonthControls
      fullMonth={mobile}
      heading={mobile ? { id: 'summary-title', label: heading } : undefined}
      latestMonth={currentMonth}
      comparison={{ enabled: compare, available: !!comparison, onChange: setCompare }}
      month={month}
      onChange={setMonth}
    />
  );

  return (
    <Box
      sx={{
        display: 'grid',
        gridTemplateColumns: {
          xs: 'minmax(0, 1fr)',
          md: isNewMonth ? 'minmax(0, 58fr) minmax(0, 42fr)' : eoraTokens.summary.columns,
        },
        alignItems: 'start',
        gap: eoraTokens.layout.panelGap,
      }}
    >
      <Stack spacing={{ xs: 3, sm: 6 }} sx={{ minWidth: 0 }}>
        {mobile && controls}
        <FramedPanel labelledBy="summary-title">
          <Stack spacing={2}>
            {!mobile && (
              <Stack
                component="header"
                direction={{ xs: 'column', sm: 'row' }}
                sx={{
                  gap: 1,
                  alignItems: { sm: 'center' },
                  justifyContent: 'space-between',
                  flexWrap: 'wrap',
                  pb: 2,
                  ...sectionRule,
                }}
              >
                <Typography component="h1" variant="h1" id="summary-title" tabIndex={-1}>
                  {heading}
                </Typography>
                {controls}
              </Stack>
            )}
            {result.status === 'loading' && (
              <Stack role="status" direction="row" sx={{ alignItems: 'center', gap: 3 }}>
                <CircularProgress size={20} aria-hidden="true" />
                <Typography>Carregando resumo do mês…</Typography>
              </Stack>
            )}
            {result.status === 'error' && (
              <Alert severity="error" action={<RetryButton headingId="summary-title" onRetry={retry} />}>
                Não foi possível carregar o resumo do mês.
              </Alert>
            )}
            {isNewMonth && previousMonth && <NewMonthBalance previousMonth={previousMonth} />}
            {result.status === 'ready' && !isNewMonth && (
              <>
                <SummaryTotals data={result.data} compact={mobile} />
                {cents(result.data.incomeDecimal) === 0n && cents(result.data.expenseDecimal) === 0n && (
                  <Typography>Nenhuma receita ou despesa consolidada neste mês.</Typography>
                )}
              </>
            )}
            {!mobile && !isNewMonth && details}
          </Stack>
        </FramedPanel>
        {mobile && share}
        {mobile && !isNewMonth && details}
      </Stack>
      <Stack spacing={6} sx={{ minWidth: 0 }}>
        {!mobile && share}
        {isNewMonth && previousMonth && <PreviousMonthEntries month={previousMonth} />}
        {!isNewMonth && compare && comparison && <SpendingIncreases comparison={comparison} month={month} />}
        {!isNewMonth && <SummaryLimits month={month} />}
      </Stack>
    </Box>
  );
}
