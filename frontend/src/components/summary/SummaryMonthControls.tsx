import { Button, Popover, Stack } from '@mui/material';
import { useState } from 'react';

import { monthLabel, offsetMonth } from '../../utils/calendar';
import { MonthField } from '../common/MonthField';

interface SummaryMonthControlsProps {
  month: string;
  onChange(month: string): void;
}

export function SummaryMonthControls({ month, onChange }: SummaryMonthControlsProps) {
  const [anchor, setAnchor] = useState<HTMLButtonElement | null>(null);
  const [draft, setDraft] = useState(month);
  const previous = offsetMonth(month, -1);
  const next = offsetMonth(month, 1);

  function closePicker() {
    setAnchor(null);
  }

  return (
    <>
      <Stack
        direction="row"
        role="group"
        aria-label="Período do balanço"
        sx={{ alignItems: 'center', flexShrink: 0, '& button': { whiteSpace: 'nowrap', px: 1 } }}
      >
        {previous && (
          <Button color="inherit" aria-label={monthLabel(previous)} onClick={() => onChange(previous)}>
            ‹ {monthLabel(previous, false).slice(0, 3)}
          </Button>
        )}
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
          {monthLabel(month, false).slice(0, 3)} ▾
        </Button>
        {next && (
          <Button color="inherit" aria-label={monthLabel(next)} onClick={() => onChange(next)}>
            {monthLabel(next, false).slice(0, 3)} ›
          </Button>
        )}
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
