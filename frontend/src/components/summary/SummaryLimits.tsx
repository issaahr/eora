import { Alert, Link, Stack, Typography } from '@mui/material';
import { Link as RouterLink } from 'react-router-dom';

import { useCategoryLimitUsage } from '../../hooks/useCategoryLimits';
import { eoraTokens } from '../../theme/eoraTokens';
import { formatDecimalCurrency } from '../../utils/currency';
import { monthlyLink } from '../../utils/reportingMonth';
import { FramedPanel } from '../common/FramedPanel';
import { RetryButton } from '../common/RetryButton';
import { LimitConsumption } from '../limits/LimitConsumption';

export function SummaryLimits({ month }: { month: string }) {
  const { usage, retryUsage } = useCategoryLimitUsage(month);

  return (
    <FramedPanel labelledBy="summary-limits">
      <Stack spacing={3}>
        <Typography
          component="h2"
          variant="button"
          id="summary-limits"
          tabIndex={-1}
          sx={{ pb: 2, borderBottom: eoraTokens.summary.panelRule, borderColor: 'text.primary' }}
        >
          Limites do mês
        </Typography>
        {usage.status === 'loading' && <Typography role="status">Carregando limites…</Typography>}
        {usage.status === 'error' && (
          <Alert
            severity="error"
            action={
              <RetryButton headingId="summary-limits" onRetry={retryUsage}>
                Recarregar limites
              </RetryButton>
            }
          >
            Não foi possível carregar os limites.
          </Alert>
        )}
        {usage.status === 'ready' &&
          (usage.data.items.length === 0 ? (
            <Typography>Nenhum limite cadastrado.</Typography>
          ) : (
            <Stack component="ul" spacing={2} sx={{ p: 0, m: 0, listStyle: 'none' }}>
              {usage.data.items.map((limit) => (
                <Stack key={limit.categoryId} component="li" sx={{ overflowWrap: 'anywhere' }}>
                  <Stack direction="row" sx={{ alignItems: 'baseline', justifyContent: 'space-between', gap: 2 }}>
                    <Typography component="h3">{limit.categoryName}</Typography>
                    {limit.exceededDecimal === '0.00' ? (
                      <Typography>{formatDecimalCurrency(limit.remainingDecimal)} restantes</Typography>
                    ) : (
                      <Typography sx={{ color: eoraTokens.summary.expenseInk }}>
                        <span aria-hidden="true">▲ </span>
                        {formatDecimalCurrency(limit.exceededDecimal)} excedidos
                      </Typography>
                    )}
                  </Stack>
                  <LimitConsumption limit={limit} />
                </Stack>
              ))}
            </Stack>
          ))}
        <Link component={RouterLink} to={monthlyLink('/limits', month)} sx={{ alignSelf: 'flex-start' }}>
          Gerenciar limites
        </Link>
      </Stack>
    </FramedPanel>
  );
}
