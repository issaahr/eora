import { LinearProgress } from '@mui/material';

import { eoraTokens } from '../../theme/eoraTokens';
import type { CategoryLimitUsage } from '../../types/categoryLimit';

export function LimitConsumption({ limit }: { limit: CategoryLimitUsage }) {
  const spent = BigInt(limit.spentDecimal.replace('.', ''));
  const ceiling = BigInt(limit.amountDecimal.replace('.', ''));
  const percent = ceiling > 0n ? Number((spent * 100n) / ceiling) : 0;
  return (
    <LinearProgress
      variant="determinate"
      value={Math.min(100, percent)}
      color="inherit"
      sx={limit.exceededDecimal !== '0.00' ? { color: eoraTokens.summary.expenseInk } : undefined}
      aria-label={`Consumo de ${limit.categoryName}`}
    />
  );
}
