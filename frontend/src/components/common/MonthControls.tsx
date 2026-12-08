import { Button, Stack, Typography } from '@mui/material';
import { useState } from 'react';

import { eoraTokens } from '../../theme/eoraTokens';
import { monthLabel, offsetMonth } from '../../utils/calendar';
import { type MonthComparison, MonthPicker } from './MonthPicker';

interface MonthControlsProps {
  month: string;
  fullMonth?: boolean;
  heading?: { id: string; label: string };
  comparison?: MonthComparison;
  latestMonth?: string;
  onChange(month: string): void;
}

export function MonthControls({
  month,
  onChange,
  fullMonth = false,
  heading,
  comparison,
  latestMonth,
}: MonthControlsProps) {
  const [anchor, setAnchor] = useState<HTMLButtonElement | null>(null);
  const previous = offsetMonth(month, -1);
  const next = offsetMonth(month, 1);

  function closePicker() {
    setAnchor(null);
  }

  const trigger = (
    <Button
      color="inherit"
      sx={
        fullMonth
          ? {
              typography: 'h4',
              fontSize: heading ? eoraTokens.typography.displaySmall : undefined,
              fontVariantCaps: 'normal',
              letterSpacing: 'normal',
              textTransform: heading ? 'none' : 'capitalize',
              whiteSpace: 'normal',
              py: 0,
            }
          : undefined
      }
      aria-label={fullMonth && !heading ? monthLabel(month) + ' · Escolher mês e ano' : 'Escolher mês e ano'}
      aria-haspopup="dialog"
      aria-expanded={Boolean(anchor)}
      onClick={(event) => {
        setAnchor(event.currentTarget);
      }}
    >
      {heading?.label ?? (fullMonth ? monthLabel(month, false) : monthLabel(month, false).slice(0, 3))}
      {'\u00a0▾'}
    </Button>
  );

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
          '& button': { px: 1 },
          '& > button': { minWidth: fullMonth ? 44 : undefined },
        }}
      >
        {previous && (
          <Button color="inherit" aria-label={monthLabel(previous)} onClick={() => onChange(previous)}>
            ‹ {fullMonth ? '' : monthLabel(previous, false).slice(0, 3)}
          </Button>
        )}
        {heading ? (
          <Typography
            component="h1"
            variant="h4"
            id={heading.id}
            aria-label={heading.label}
            tabIndex={-1}
            sx={{ textAlign: 'center', minWidth: 0 }}
          >
            {trigger}
          </Typography>
        ) : (
          trigger
        )}
        {next && (
          <Button
            color="inherit"
            disabled={!!latestMonth && next > latestMonth}
            aria-label={monthLabel(next)}
            onClick={() => onChange(next)}
          >
            {fullMonth ? '' : monthLabel(next, false).slice(0, 3)} ›
          </Button>
        )}
      </Stack>
      {anchor && (
        <MonthPicker
          anchor={anchor}
          month={month}
          comparison={comparison}
          latestMonth={latestMonth}
          onClose={closePicker}
          onSelect={(value) => {
            onChange(value);
            closePicker();
          }}
        />
      )}
    </>
  );
}
