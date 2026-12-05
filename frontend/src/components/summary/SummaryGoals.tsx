import { Alert, Box, Link, Stack, Typography } from '@mui/material';
import { Link as RouterLink } from 'react-router-dom';

import { useSavingsGoals } from '../../hooks/useSavingsGoals';
import { eoraTokens } from '../../theme/eoraTokens';
import { FramedPanel } from '../common/FramedPanel';
import { RetryButton } from '../common/RetryButton';
import { GoalProgress } from '../goals/GoalProgress';

export function SummaryGoals() {
  const { result, retry } = useSavingsGoals();
  return (
    <FramedPanel labelledBy="summary-goals">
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
            <Stack component="ul" spacing={4} sx={{ p: 0, m: 0, listStyle: 'none' }}>
              {result.data.map((goal) => (
                <Box key={goal.id} component="li" sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
                  <Typography component="h3" variant="h6" sx={{ mb: 2 }}>
                    {goal.name}
                  </Typography>
                  <Typography color="text.secondary" sx={{ mb: 2 }}>
                    Prazo em {goal.targetDate.split('-').reverse().join('/')}
                  </Typography>
                  <GoalProgress goal={goal} />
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
    </FramedPanel>
  );
}
