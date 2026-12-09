import { Paper } from '@mui/material';
import type { ReactNode } from 'react';

import { panelFrame } from '../../theme/panelFrame';

export function FramedPanel({ labelledBy, children }: { labelledBy: string; children: ReactNode }) {
  return (
    <Paper
      component="section"
      aria-labelledby={labelledBy}
      variant="outlined"
      sx={(theme) => ({
        ...panelFrame(theme),
        p: { xs: 4, sm: 5 },
      })}
    >
      {children}
    </Paper>
  );
}
