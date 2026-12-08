import { Button, Popover, Stack } from '@mui/material';
import { useState } from 'react';

import { monthLabel, offsetMonth } from '../../utils/calendar';
import { MonthField } from './MonthField';

interface MonthControlsProps {
  month: string;
  fullMonth?: boolean;
  onChange(month: string): void;
}

export function MonthControls({ month, onChange, fullMonth = false }: MonthControlsProps) {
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
        aria-label="Período"
        sx={{
          alignItems: 'center',
          justifyContent: fullMonth ? 'space-between' : undefined,
          flexShrink: 0,
          '& button': { whiteSpace: 'nowrap', px: 1 },
        }}
      >
        {previous && (
          <Button color="inherit" aria-label={monthLabel(previous)} onClick={() => onChange(previous)}>
            ‹ {fullMonth ? '' : monthLabel(previous, false).slice(0, 3)}
          </Button>
        )}
        <Button
          color="inherit"
          sx={
            fullMonth
              ? {
                  typography: 'h4',
                  fontVariantCaps: 'normal',
                  letterSpacing: 'normal',
                  textTransform: 'capitalize',
                  py: 0,
                }
              : undefined
          }
          aria-label={fullMonth ? monthLabel(month) + ' · Escolher mês e ano' : 'Escolher mês e ano'}
          aria-haspopup="dialog"
          aria-expanded={Boolean(anchor)}
          onClick={(event) => {
            setDraft(month);
            setAnchor(event.currentTarget);
          }}
        >
          {fullMonth ? monthLabel(month, false) : monthLabel(month, false).slice(0, 3)} ▾
        </Button>
        {next && (
          <Button color="inherit" aria-label={monthLabel(next)} onClick={() => onChange(next)}>
            {fullMonth ? '' : monthLabel(next, false).slice(0, 3)} ›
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
