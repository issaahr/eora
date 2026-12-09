import {
  Alert,
  Box,
  Button,
  Checkbox,
  Drawer,
  FormControlLabel,
  Popover,
  Stack,
  Tab,
  Tabs,
  Typography,
  useMediaQuery,
} from '@mui/material';
import { useTheme } from '@mui/material/styles';
import { useId, useState } from 'react';

import { useLedgerMonths } from '../../hooks/useLedgerMonths';
import { monthLabel, offsetMonth, todayInFortaleza } from '../../utils/calendar';

export interface MonthComparison {
  enabled: boolean;
  available: boolean;
  onChange(enabled: boolean): void;
}

interface MonthPickerProps {
  month: string;
  anchor: HTMLElement;
  latestMonth?: string;
  comparison?: MonthComparison;
  onSelect(month: string): void;
  onClose(): void;
}

export function MonthPicker({ month, anchor, comparison, latestMonth, onSelect, onClose }: MonthPickerProps) {
  const id = useId();
  const mobile = useMediaQuery(useTheme().breakpoints.down('sm'));
  const [view, setView] = useState<'month' | 'year'>('month');
  const [year, setYear] = useState(Number(month.slice(0, 4)));
  const months = useLedgerMonths(view === 'month' ? year : null);
  const today = todayInFortaleza().slice(0, 7);
  const previous = offsetMonth(month, -1);
  const lastYear = latestMonth ? Number(latestMonth.slice(0, 4)) : 9999;
  const groupStart = year - ((year - 1) % 12);
  const groupEnd = Math.min(groupStart + 11, 9999);
  const step = view === 'year' ? 12 : 1;
  const heading = view === 'year' ? groupStart + ' – ' + groupEnd : year;
  const explanation = 'A consulta por intervalo ainda não está disponível.';
  const yearString = String(year).padStart(4, '0');

  const content = (
    <Stack spacing={1} sx={{ p: 3 }}>
      {mobile && (
        <Box aria-hidden="true" sx={{ alignSelf: 'center', width: 44, height: 4, bgcolor: 'text.secondary' }} />
      )}
      <Tabs
        value={view}
        onChange={(_, value: 'month' | 'year') => setView(value)}
        aria-label="Escolher período"
        sx={{ '& .MuiTab-root': { minWidth: 0, px: 3 } }}
      >
        <Tab id={id + '-month'} aria-controls={id + '-panel'} value="month" label="Mês" />
        <Tab id={id + '-year'} aria-controls={id + '-panel'} value="year" label="Ano" />
        <Tab value="range" label="Período" disabled aria-describedby={id + '-range'} />
      </Tabs>
      <Box role="tabpanel" id={id + '-panel'} aria-labelledby={id + '-' + view}>
        <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between' }}>
          <Button
            color="inherit"
            disabled={view === 'year' ? groupStart === 1 : year === 1}
            aria-label={view === 'year' ? 'Anos anteriores' : 'Ano anterior'}
            onClick={() => setYear(Math.max(1, year - step))}
          >
            ‹
          </Button>
          <Typography variant="h4" component="h2">
            {heading}
          </Typography>
          <Button
            color="inherit"
            disabled={view === 'year' ? groupEnd >= lastYear : year >= lastYear}
            aria-label={view === 'year' ? 'Próximos anos' : 'Próximo ano'}
            onClick={() => setYear(Math.min(lastYear, year + step))}
          >
            ›
          </Button>
        </Stack>
        <Box
          sx={{
            display: 'grid',
            gridTemplateColumns: { xs: 'repeat(3,minmax(0,1fr))', sm: 'repeat(4,minmax(0,1fr))' },
            gap: 1,
            '& button': { minWidth: 0 },
          }}
        >
          {view === 'year'
            ? Array.from({ length: groupEnd - groupStart + 1 }, (_, index) => {
                const choice = groupStart + index;
                return (
                  <Button
                    key={choice}
                    disabled={choice > lastYear}
                    aria-pressed={choice === year}
                    onClick={() => {
                      setYear(choice);
                      setView('month');
                    }}
                  >
                    {choice}
                  </Button>
                );
              })
            : Array.from({ length: 12 }, (_, index) => {
                const value = yearString + '-' + String(index + 1).padStart(2, '0');
                const selected = value === month;
                const empty = months.status === 'ready' && !months.values.includes(index + 1);
                return (
                  <Button
                    key={value}
                    disabled={!!latestMonth && value > latestMonth}
                    aria-label={monthLabel(value)}
                    aria-pressed={selected}
                    aria-current={value === today ? 'date' : undefined}
                    title={empty ? 'Sem lançamentos ativos' : undefined}
                    sx={{
                      color: selected ? 'primary.main' : empty ? 'text.secondary' : 'text.primary',
                      borderBottom: '2px solid',
                      borderBottomStyle: !selected && value === today ? 'dotted' : 'solid',
                      borderBottomColor: selected || value === today ? 'currentColor' : 'transparent',
                    }}
                    onClick={() => onSelect(value)}
                  >
                    {monthLabel(value, false).slice(0, 3)}
                  </Button>
                );
              })}
        </Box>
        {view === 'month' && months.status === 'loading' && (
          <Typography role="status" variant="body2">
            Consultando meses com lançamentos…
          </Typography>
        )}
        {view === 'month' && months.status === 'error' && (
          <Alert severity="warning" action={<Button onClick={months.retry}>Tentar novamente</Button>}>
            Não foi possível identificar os meses com lançamentos.
          </Alert>
        )}
      </Box>
      <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap' }}>
        <Button sx={{ textDecoration: 'underline' }} onClick={() => onSelect(today)}>
          Ir para hoje
        </Button>
        {comparison && previous && (
          <FormControlLabel
            sx={{ m: 0 }}
            control={
              <Checkbox
                size="small"
                checked={comparison.available && comparison.enabled}
                disabled={!comparison.available}
                onChange={(_, checked) => comparison.onChange(checked)}
              />
            }
            label={'Comparar com ' + monthLabel(previous, false)}
          />
        )}
      </Stack>
      <Typography variant="body2" color="text.secondary" id={id + '-range'}>
        {explanation}
      </Typography>
    </Stack>
  );
  const paper = { role: 'dialog', 'aria-modal': true, 'aria-label': 'Escolher mês e ano' } as const;
  return mobile ? (
    <Drawer
      open
      anchor="bottom"
      onClose={onClose}
      slotProps={{
        paper: {
          ...paper,
          sx: { borderTop: 2, borderColor: 'text.primary', maxHeight: '95dvh', pb: 'env(safe-area-inset-bottom)' },
        },
      }}
    >
      {content}
    </Drawer>
  ) : (
    <Popover
      open
      anchorEl={anchor}
      onClose={onClose}
      anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      transformOrigin={{ vertical: 'top', horizontal: 'right' }}
      slotProps={{ paper: { ...paper, sx: { width: '24rem', border: 2, borderColor: 'text.primary' } } }}
    >
      {content}
    </Popover>
  );
}
