import { Box, Button, Link, Stack, Typography } from '@mui/material';
import { useState } from 'react';
import { Link as RouterLink, Outlet, useNavigate, useOutletContext } from 'react-router-dom';

import { FramedPanel } from '../components/common/FramedPanel';
import { GoalProgress } from '../components/goals/GoalProgress';
import { SummaryTotals } from '../components/summary/SummaryTotals';
import { AppLayout } from '../layout/AppLayout';
import type { SavingsGoal } from '../types/savingsGoal';
import { formatDecimalCurrency } from '../utils/currency';

const goal: SavingsGoal = {
  id: 1,
  name: 'Viagem em julho',
  targetDate: '2027-07-01',
  targetAmountDecimal: '4000.00',
  reservedAmountDecimal: '1800.00',
  remainingAmountDecimal: '2200.00',
  progressPercent: 45,
  monthlyAmountDecimal: null,
  status: 'Active',
  version: 'demo',
};

const entries = [
  { date: '05/11', description: 'Salário fictício', amount: '4200.00' },
  { date: '08/11', description: 'Mercado Central', amount: '-312.00' },
  { date: '11/11', description: 'Conta de luz', amount: '-174.50' },
];
const importedEntry = { date: '24/11', description: 'Ração', amount: '-89.00' };

interface DemoState {
  imported: boolean;
  importSample(): void;
}

export function DemoWorkspace() {
  const [imported, setImported] = useState(false);
  const navigate = useNavigate();
  return (
    <AppLayout
      width="wide"
      demo
      onLogout={async () => {
        await navigate('/login', { replace: true });
      }}
    >
      <Typography color="text.secondary" sx={{ mb: 4 }}>
        Demonstração · novembro de 2026
      </Typography>
      <Outlet context={{ imported, importSample: () => setImported(true) } satisfies DemoState} />
    </AppLayout>
  );
}

export function DemoSummary() {
  const { imported } = useOutletContext<DemoState>();
  return (
    <Box
      sx={{
        display: 'grid',
        gap: 6,
        gridTemplateColumns: { xs: 'minmax(0,1fr)', md: 'minmax(0, 3fr) minmax(0, 2fr)' },
        alignItems: 'start',
      }}
    >
      <FramedPanel labelledBy="demo-summary">
        <Stack spacing={4}>
          <Typography id="demo-summary" variant="h1">
            Balanço de novembro
          </Typography>
          <SummaryTotals
            data={{
              incomeDecimal: '4200.00',
              expenseDecimal: imported ? '575.50' : '486.50',
              netMovementDecimal: imported ? '3624.50' : '3713.50',
            }}
          />
          <Link component={RouterLink} to="/demo/history">
            Ver Livro-caixa do mês
          </Link>
        </Stack>
      </FramedPanel>
      <FramedPanel labelledBy="demo-goal">
        <Stack spacing={3}>
          <Typography id="demo-goal" variant="h3" component="h2">
            {goal.name}
          </Typography>
          <GoalProgress goal={goal} />
          <Link component={RouterLink} to="/demo/goals">
            Ver meta
          </Link>
        </Stack>
      </FramedPanel>
    </Box>
  );
}

export function DemoHistory() {
  const { imported } = useOutletContext<DemoState>();
  return (
    <FramedPanel labelledBy="demo-ledger">
      <Typography variant="h1" id="demo-ledger">
        Livro-caixa
      </Typography>
      <Stack component="ul" sx={{ listStyle: 'none', p: 0 }}>
        {(imported ? [...entries, importedEntry] : entries).map((entry) => (
          <Stack
            component="li"
            key={entry.description}
            direction="row"
            sx={{ gap: 3, flexWrap: 'wrap', alignItems: 'baseline', py: 2, borderBottom: 1, borderColor: 'divider' }}
          >
            <Typography color="text.secondary">{entry.date}</Typography>
            <Typography sx={{ flex: 1 }}>{entry.description}</Typography>
            <Typography variant="amount">{formatDecimalCurrency(entry.amount)}</Typography>
          </Stack>
        ))}
      </Stack>
    </FramedPanel>
  );
}

export function DemoImports() {
  const { imported, importSample } = useOutletContext<DemoState>();
  return (
    <FramedPanel labelledBy="demo-import">
      <Stack spacing={3} sx={{ alignItems: 'start' }}>
        <Typography variant="h1" id="demo-import">
          Importar
        </Typography>
        <Typography>
          Simule a leitura de uma compra de ração de {formatDecimalCurrency('89.00')} no cartão fictício.
        </Typography>
        <Button variant="contained" disabled={imported} onClick={importSample}>
          Simular importação
        </Button>
        {imported && <Typography role="status">Compra importada no Livro-caixa.</Typography>}
        <Link component={RouterLink} to="/demo/summary">
          Ver resumo do mês
        </Link>
      </Stack>
    </FramedPanel>
  );
}

export function DemoGoals() {
  return (
    <FramedPanel labelledBy="demo-goals">
      <Stack spacing={3}>
        <Typography variant="h1" id="demo-goals">
          Metas de economia
        </Typography>
        <Typography variant="h3" component="h2">
          {goal.name}
        </Typography>
        <Typography>
          {formatDecimalCurrency(goal.reservedAmountDecimal)} reservados de{' '}
          {formatDecimalCurrency(goal.targetAmountDecimal)}.
        </Typography>
        <GoalProgress goal={goal} />
      </Stack>
    </FramedPanel>
  );
}
