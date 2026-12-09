import { Box, Stack } from '@mui/material';
import type { ReactNode } from 'react';

export function PageHeader({ children, actions }: { children: ReactNode; actions?: ReactNode }) {
  return (
    <Stack
      component="header"
      direction="row"
      useFlexGap
      sx={{ minWidth: 0, gap: 3, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between' }}
    >
      <Box sx={{ minWidth: 0, maxWidth: '100%' }}>{children}</Box>
      {actions && (
        <Stack
          direction="row"
          useFlexGap
          sx={{ minWidth: 0, maxWidth: '100%', gap: 2, flexWrap: 'wrap', alignItems: 'center' }}
        >
          {actions}
        </Stack>
      )}
    </Stack>
  );
}
