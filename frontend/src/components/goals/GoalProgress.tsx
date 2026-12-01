import { Box, LinearProgress, Stack, Typography } from '@mui/material';

import type { SavingsGoal } from '../../types/savingsGoal';
import { formatDecimalCurrency } from '../../utils/currency';

const percent = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 2 });

export function GoalProgress({ goal }: { goal: SavingsGoal }) {
  return (
    <Stack spacing={2}>
      <Typography>
        {formatDecimalCurrency(goal.reservedAmountDecimal)} reservados de{' '}
        {formatDecimalCurrency(goal.targetAmountDecimal)}
      </Typography>
      <LinearProgress variant="determinate" value={goal.progressPercent} aria-label={`Progresso de ${goal.name}`} />
      <Stack direction="row" useFlexGap sx={{ gap: 2, flexWrap: 'wrap', justifyContent: 'space-between' }}>
        <Typography>{percent.format(goal.progressPercent)}% atingidos</Typography>
        <Typography>{formatDecimalCurrency(goal.remainingAmountDecimal)} restantes</Typography>
      </Stack>
      {goal.status === 'Reached' && <Typography color="success.main">Meta atingida</Typography>}
      {goal.status === 'Overdue' && <Typography color="error.main">Prazo vencido</Typography>}
      {goal.monthlyAmountDecimal !== null && (
        <Typography>
          <Box component="span" sx={{ fontWeight: 'bold' }}>
            {formatDecimalCurrency(goal.monthlyAmountDecimal)}
          </Box>{' '}
          por mês até o prazo
        </Typography>
      )}
    </Stack>
  );
}
