import { Box, Stack, Typography } from '@mui/material';

import { EoraMark } from './EoraMark';

export function EoraBrand() {
  return (
    <Stack component="span" direction="row" aria-hidden="true" sx={{ alignItems: 'center', gap: 2 }}>
      <EoraMark />
      <Typography component="span" variant="h4">
        e
        <Box component="span" sx={{ color: 'primary.main' }}>
          o
        </Box>
        ra
      </Typography>
    </Stack>
  );
}
