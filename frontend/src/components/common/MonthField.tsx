import { TextField } from '@mui/material';
import { useState } from 'react';

import { isCalendarMonth } from '../../utils/calendar';

interface MonthFieldProps {
  month: string;
  onChange(month: string): void;
}

export function MonthField({ month, onChange }: MonthFieldProps) {
  const [draft, setDraft] = useState<{ month: string; value: string }>();

  return (
    <TextField
      label="Mês"
      type="month"
      placeholder="AAAA-MM"
      slotProps={{ inputLabel: { shrink: true } }}
      value={draft?.month === month ? draft.value : month}
      onChange={({ target: { type, value } }) => {
        if (isCalendarMonth(value)) {
          setDraft(undefined);
          onChange(value);
        } else if (type === 'text') {
          setDraft({ month, value });
        }
      }}
      onBlur={() => setDraft(undefined)}
      sx={{ '& input': { colorScheme: 'dark' } }}
      fullWidth
    />
  );
}
