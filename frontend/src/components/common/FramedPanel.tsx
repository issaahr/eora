import { Paper } from '@mui/material';
import type { ReactNode } from 'react';

import { eoraTokens } from '../../theme/eoraTokens';

export function FramedPanel({ labelledBy, children }: { labelledBy: string; children: ReactNode }) {
  const { width, inset, outer } = eoraTokens.frame;
  return (
    <Paper
      component="section"
      aria-labelledby={labelledBy}
      variant="outlined"
      sx={(theme) => ({
        minWidth: 0,
        p: { xs: 4, sm: 5 },
        overflowWrap: 'anywhere',
        borderColor: 'text.primary',
        borderWidth: width,
        boxShadow: `0 0 0 ${inset} ${theme.palette.background.paper}, 0 0 0 ${outer} ${theme.palette.text.primary}`,
      })}
    >
      {children}
    </Paper>
  );
}
