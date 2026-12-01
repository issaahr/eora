import { Alert, Box, Button, Stack, Typography } from '@mui/material';
import { useId, useState } from 'react';

import { FramedPanel } from '../components/common/FramedPanel';
import { GoalProgress } from '../components/goals/GoalProgress';
import { SavingsContributionForm } from '../components/goals/SavingsContributionForm';
import { SavingsGoalForm } from '../components/goals/SavingsGoalForm';
import { useSavingsContributions, useSavingsGoals } from '../hooks/useSavingsGoals';
import type { SavingsContribution, SavingsGoal } from '../types/savingsGoal';
import { formatDecimalCurrency } from '../utils/currency';

function Contributions({ goal, onSaved }: { goal: SavingsGoal; onSaved(): void }) {
  const { result, retry, saveContribution } = useSavingsContributions(goal.id);
  const [dialog, setDialog] = useState<{ contribution?: SavingsContribution }>();
  return (
    <Stack spacing={2}>
      <Stack direction="row" useFlexGap sx={{ gap: 2, alignItems: 'center', flexWrap: 'wrap' }}>
        <Typography component="h3" variant="h6">
          Aportes
        </Typography>
        <Button variant="outlined" onClick={() => setDialog({})}>
          Novo aporte
        </Button>
      </Stack>
      {result.status === 'loading' && <Typography role="status">Carregando aportes…</Typography>}
      {result.status === 'error' && (
        <Alert severity="error" action={<Button onClick={retry}>Tentar novamente</Button>}>
          Não foi possível carregar os aportes.
        </Alert>
      )}
      {result.status === 'ready' &&
        (result.data.length === 0 ? (
          <Typography>Nenhum aporte registrado.</Typography>
        ) : (
          <Stack component="ul" spacing={2} sx={{ p: 0, m: 0, listStyle: 'none' }}>
            {result.data.map((contribution) => (
              <Stack
                key={contribution.id}
                component="li"
                direction="row"
                useFlexGap
                sx={{ gap: 2, alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap' }}
              >
                <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
                  <Typography variant="amount">{formatDecimalCurrency(contribution.amountDecimal)}</Typography>
                  {contribution.transfer && (
                    <Typography>Transferência vinculada: {contribution.transfer.description}</Typography>
                  )}
                </Box>
                <Button onClick={() => setDialog({ contribution })}>Corrigir aporte</Button>
              </Stack>
            ))}
          </Stack>
        ))}
      {dialog && (
        <SavingsContributionForm
          contribution={dialog.contribution}
          onClose={() => setDialog(undefined)}
          onSave={async (id, request, version) => {
            await saveContribution(id, request, version);
            setDialog(undefined);
            onSaved();
          }}
        />
      )}
    </Stack>
  );
}

function GoalCard({
  goal,
  onEdit,
  onContributionSaved,
}: {
  goal: SavingsGoal;
  onEdit(): void;
  onContributionSaved(): void;
}) {
  const heading = useId();
  const [expanded, setExpanded] = useState(false);
  return (
    <FramedPanel labelledBy={heading}>
      <Stack spacing={3}>
        <Box sx={{ overflowWrap: 'anywhere' }}>
          <Typography id={heading} component="h2" variant="h5">
            {goal.name}
          </Typography>
          <Typography color="text.secondary">Prazo em {goal.targetDate.split('-').reverse().join('/')}</Typography>
        </Box>
        <GoalProgress goal={goal} />
        <Stack direction="row" useFlexGap sx={{ gap: 1, flexWrap: 'wrap' }}>
          <Button onClick={onEdit}>Editar meta</Button>
          <Button onClick={() => setExpanded(!expanded)} aria-expanded={expanded}>
            {expanded ? 'Ocultar aportes' : 'Ver aportes'}
          </Button>
        </Stack>
        {expanded && <Contributions goal={goal} onSaved={onContributionSaved} />}
      </Stack>
    </FramedPanel>
  );
}

export function SavingsGoalsPage() {
  const { result, retry, saveGoal } = useSavingsGoals();
  const [dialog, setDialog] = useState<{ goal?: SavingsGoal }>();
  const [notice, setNotice] = useState('');
  return (
    <Stack spacing={4}>
      <Stack
        direction="row"
        useFlexGap
        sx={{ gap: 2, flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between' }}
      >
        <Typography component="h1" variant="h1">
          Metas
        </Typography>
        <Button
          variant="contained"
          onClick={() => {
            setNotice('');
            setDialog({});
          }}
        >
          Nova meta
        </Button>
      </Stack>
      {notice && (
        <Alert severity="success" role="status" onClose={() => setNotice('')}>
          {notice}
        </Alert>
      )}
      {result.status === 'loading' && <Typography role="status">Carregando metas…</Typography>}
      {result.status === 'error' && (
        <Alert severity="error" action={<Button onClick={retry}>Tentar novamente</Button>}>
          Não foi possível carregar as metas.
        </Alert>
      )}
      {result.status === 'ready' &&
        (result.data.length === 0 ? (
          <Typography>Nenhuma meta cadastrada.</Typography>
        ) : (
          result.data.map((goal) => (
            <GoalCard
              key={goal.id}
              goal={goal}
              onEdit={() => {
                setNotice('');
                setDialog({ goal });
              }}
              onContributionSaved={() => {
                setNotice('Aporte salvo.');
                retry();
              }}
            />
          ))
        ))}
      {dialog && (
        <SavingsGoalForm
          goal={dialog.goal}
          onClose={() => setDialog(undefined)}
          onSave={async (request, creationKey) => {
            await saveGoal(request, creationKey, dialog.goal);
            setDialog(undefined);
            setNotice('Meta salva.');
          }}
        />
      )}
    </Stack>
  );
}
