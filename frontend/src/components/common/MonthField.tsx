import { TextField } from '@mui/material';

import { isCalendarMonth } from '../../utils/calendar';

interface MonthFieldProps {
  month: string;
  onChange(month: string): void;
}

export function MonthField({ month, onChange }: MonthFieldProps) {
  return (
    <TextField
      label="Mês"
      type="month"
      slotProps={{ inputLabel: { shrink: true } }}
      value={month}
      onChange={({ target: { value } }) => {
        if (isCalendarMonth(value)) onChange(value);
      }}
      sx={{ '& input': { colorScheme: 'dark' } }}
      fullWidth
    />
  );
}
