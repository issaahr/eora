import { Alert, Box, LinearProgress, Link, Stack, Typography } from '@mui/material';
import { Link as RouterLink } from 'react-router-dom';

import { useSavingsGoals } from '../../hooks/useSavingsGoals';
import { eoraTokens } from '../../theme/eoraTokens';
import { formatDecimalCurrency } from '../../utils/currency';
import { RetryButton } from '../common/RetryButton';

export function SummaryGoals() {
  const { result, retry } = useSavingsGoals();
  return (
    <Box component="section" aria-labelledby="summary-goals">
      <Stack spacing={3}>
        <Typography
          component="h2"
          variant="button"
          id="summary-goals"
          tabIndex={-1}
          sx={{ pb: 2, borderBottom: eoraTokens.summary.panelRule, borderColor: 'text.primary' }}
        >
          Progresso atual das metas
        </Typography>
        {result.status === 'loading' && <Typography role="status">Carregando metas…</Typography>}
        {result.status === 'error' && (
          <Alert
            severity="error"
            action={
              <RetryButton headingId="summary-goals" onRetry={retry}>
                Recarregar metas
              </RetryButton>
            }
          >
            Não foi possível carregar as metas.
          </Alert>
        )}
        {result.status === 'ready' &&
          (result.data.length === 0 ? (
            <Typography>Nenhuma meta cadastrada.</Typography>
          ) : (
            <Stack component="ul" spacing={2} sx={{ p: 0, m: 0, listStyle: 'none' }}>
              {result.data.map((goal) => (
                <Box key={goal.id} component="li" sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
                  <Box component="details">
                    <Stack
                      component="summary"
                      direction="row"
                      sx={{ cursor: 'pointer', alignItems: 'baseline', justifyContent: 'space-between', gap: 2 }}
                    >
                      <Typography component="span">{goal.name}</Typography>
                      <Typography variant="amount">{goal.progressPercent.toLocaleString('pt-BR')}%</Typography>
                    </Stack>
                    <Typography variant="body2" color="text.secondary">
                      Prazo em {goal.targetDate.split('-').reverse().join('/')} ·{' '}
                      {formatDecimalCurrency(goal.remainingAmountDecimal)} restantes
                    </Typography>
                  </Box>
                  <LinearProgress
                    variant="determinate"
                    value={goal.progressPercent}
                    aria-label={`Progresso de ${goal.name}`}
                  />
                </Box>
              ))}
            </Stack>
          ))}
        <Link
          component={RouterLink}
          to="/goals"
          sx={{
            display: 'inline-flex',
            alignItems: 'center',
            minHeight: eoraTokens.touchTarget,
            alignSelf: 'flex-start',
          }}
        >
          Gerenciar metas
        </Link>
      </Stack>
    </Box>
  );
}
