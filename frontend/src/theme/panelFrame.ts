import type { Theme } from '@mui/material/styles';

import { eoraTokens } from './eoraTokens';

export function panelFrame(theme: Theme) {
  const { width, inset, outer } = eoraTokens.frame;
  return {
    minWidth: 0,
    overflowWrap: 'anywhere',
    bgcolor: 'background.paper',
    border: `${width} solid`,
    borderColor: 'text.primary',
    boxShadow: `0 0 0 ${inset} ${theme.palette.background.paper}, 0 0 0 ${outer} ${theme.palette.text.primary}`,
  };
}
