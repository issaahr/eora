import { Alert, Box, Link, Stack, Typography } from '@mui/material';
import type { ReactNode } from 'react';
import { Link as RouterLink } from 'react-router-dom';

import { useRecentEntries } from '../../hooks/useRecentEntries';
import { EoraMark } from '../../layout/EoraMark';
import { eoraTokens } from '../../theme/eoraTokens';
import { monthLabel } from '../../utils/calendar';
import { historyLink } from '../../utils/historyLinks';
import { FramedPanel } from '../common/FramedPanel';
import { RetryButton } from '../common/RetryButton';
import { EntryAmount } from '../history/EntryAmount';

function BalanceRow({ label, value, bold = false }: { label: string; value: ReactNode; bold?: boolean }) {
  return (
    <Box sx={{ display: 'flex', alignItems: 'baseline', gap: 1, fontWeight: bold ? 700 : 400 }}>
      <Typography
        component="dt"
        sx={{ fontWeight: 'inherit', minWidth: 0, fontSize: { sm: eoraTokens.summary.totalSize } }}
      >
        {label}
      </Typography>
      <Box aria-hidden="true" sx={{ flex: 1, borderBottom: eoraTokens.summary.guideRule, color: 'text.secondary' }} />
      <Typography
        component="dd"
        variant="amount"
        sx={{ m: 0, color: 'text.secondary', fontWeight: 'inherit', maxWidth: '55%', overflowWrap: 'anywhere' }}
      >
        {value}
      </Typography>
    </Box>
  );
}

export function NewMonthBalance({ previousMonth }: { previousMonth: string }) {
  return (
    <>
      <Box component="section" aria-label="Totais do mês">
        <Stack component="dl" spacing={2} sx={{ m: 0 }}>
          <BalanceRow label="Entradas" value="0,00" />
          <BalanceRow label="Saídas" value="0,00" />
          <BalanceRow label="Saldo do período" value="0,00" bold />
          <BalanceRow label="Lançamentos" value="0" />
        </Stack>
      </Box>
      <Stack
        spacing={2}
        sx={{ alignItems: 'center', textAlign: 'center', pt: { xs: 2, sm: 16 }, pb: { xs: 1, sm: 4 } }}
      >
        <EoraMark size={96} />
        <Typography component="p" sx={{ fontSize: eoraTokens.summary.balanceSize }}>
          A despensa está vazia.
        </Typography>
        <Typography color="text.secondary" sx={{ fontStyle: 'italic', maxWidth: '24em' }}>
          Quando o primeiro lançamento entrar, o balanço começa a se desenhar.
        </Typography>
        <Link component={RouterLink} to={historyLink(previousMonth)} sx={{ fontStyle: 'italic' }}>
          Revisar {monthLabel(previousMonth, false)} no Livro-caixa
        </Link>
      </Stack>
    </>
  );
}

export function PreviousMonthEntries({ month }: { month: string }) {
  const { result, retry } = useRecentEntries(month);
  return (
    <FramedPanel labelledBy="previous-entries">
      <Typography
        component="h2"
        variant="button"
        id="previous-entries"
        tabIndex={-1}
        sx={{ pb: 1, mb: 2, borderBottom: eoraTokens.summary.panelRule }}
      >
        Últimos lançamentos · {monthLabel(month, false)}
      </Typography>
      {result.status === 'loading' && <Typography role="status">Carregando lançamentos…</Typography>}
      {result.status === 'error' && (
        <Alert severity="error" action={<RetryButton headingId="previous-entries" onRetry={retry} />}>
          Não foi possível carregar os lançamentos.
        </Alert>
      )}
      {result.status === 'ready' &&
        (result.items.length ? (
          <Stack component="dl" spacing={2} sx={{ m: 0 }}>
            {result.items.map((entry) => (
              <BalanceRow key={entry.id} label={entry.description} value={<EntryAmount transaction={entry} />} />
            ))}
          </Stack>
        ) : (
          <Typography>Nenhum lançamento neste mês.</Typography>
        ))}
    </FramedPanel>
  );
}
