import { Box, Button, Popover, Stack } from '@mui/material';
import { useState } from 'react';

import { monthLabel, previousMonth } from '../../utils/calendar';
import { MonthField } from '../common/MonthField';

interface SummaryMonthControlsProps {
  month: string;
  onChange(month: string): void;
}

export function SummaryMonthControls({ month, onChange }: SummaryMonthControlsProps) {
  const [anchor, setAnchor] = useState<HTMLButtonElement | null>(null);
  const [draft, setDraft] = useState(month);
  const shortcuts = [previousMonth(month, 1), previousMonth(month, 2)].filter((value) => value !== null);

  function closePicker() {
    setAnchor(null);
  }

  return (
    <>
      <Stack direction="row" role="group" aria-label="Período do balanço" sx={{ alignItems: 'center' }}>
        {shortcuts.map((period) => (
          <Stack key={period} direction="row" sx={{ alignItems: 'center' }}>
            <Button color="inherit" aria-label={monthLabel(period)} onClick={() => onChange(period)}>
              {monthLabel(period, false).slice(0, 3)}
            </Button>
            <Box component="span" aria-hidden="true" sx={{ color: 'text.secondary' }}>
              ·
            </Box>
          </Stack>
        ))}
        <Button
          color="inherit"
          aria-label="Escolher mês e ano"
          aria-haspopup="dialog"
          aria-expanded={Boolean(anchor)}
          onClick={(event) => {
            setDraft(month);
            setAnchor(event.currentTarget);
          }}
        >
          Ano
        </Button>
      </Stack>
      <Popover
        open={Boolean(anchor)}
        anchorEl={anchor}
        onClose={closePicker}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
        slotProps={{ paper: { role: 'dialog', 'aria-label': 'Escolher mês e ano' } }}
      >
        <Stack spacing={3} sx={{ p: 4, width: '16rem', maxWidth: '100%' }}>
          <MonthField month={draft} onChange={setDraft} />
          <Button
            variant="contained"
            onClick={() => {
              onChange(draft);
              closePicker();
            }}
          >
            Aplicar mês
          </Button>
        </Stack>
      </Popover>
    </>
  );
}
