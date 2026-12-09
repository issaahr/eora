import { Alert, Box, Button, Stack, Typography } from '@mui/material';
import { Fragment, useEffect, useId, useRef, useState } from 'react';

import { ConfirmDialog } from '../components/common/ConfirmDialog';
import { FramedPanel } from '../components/common/FramedPanel';
import { PageHeader } from '../components/common/PageHeader';
import { RetryButton } from '../components/common/RetryButton';
import { GoalProgress } from '../components/goals/GoalProgress';
import { SavingsContributionForm } from '../components/goals/SavingsContributionForm';
import { SavingsGoalForm } from '../components/goals/SavingsGoalForm';
import { useSavingsContributions, useSavingsGoals } from '../hooks/useSavingsGoals';
import { savingsGoalConflict } from '../services/savingsGoalService';
import { eoraTokens } from '../theme/eoraTokens';
import type { SavingsContribution, SavingsGoal } from '../types/savingsGoal';
import { formatDecimalCurrency } from '../utils/currency';
import { savingsTransferLabel } from '../utils/savingsTransferLabel';

function Contributions({ goal, onChanged }: { goal: SavingsGoal; onChanged(notice: string): void }) {
  const { result, retry, saveContribution, cancelContribution } = useSavingsContributions(goal.id);
  const [dialog, setDialog] = useState<{ contribution?: SavingsContribution }>();
  const [pendingCancellation, setPendingCancellation] = useState<SavingsContribution>();
  const [cancelling, setCancelling] = useState(false);
  const [cancellationError, setCancellationError] = useState('');

  const heading = useRef<HTMLHeadingElement>(null);
  const returnFocusTo = useRef<HTMLElement | null>(null);

  useEffect(() => {
    if (!dialog && !pendingCancellation && returnFocusTo.current) {
      const target = returnFocusTo.current;
      returnFocusTo.current = null;
      (target.isConnected ? target : heading.current)?.focus();
    }
  }, [dialog, pendingCancellation]);

  async function confirmCancellation() {
    if (!pendingCancellation || cancelling) return;
    setCancellationError('');
    setCancelling(true);
    try {
      await cancelContribution(pendingCancellation);
      returnFocusTo.current = heading.current;
      setPendingCancellation(undefined);
      onChanged('Aporte cancelado.');
    } catch (error) {
      setCancellationError(
        savingsGoalConflict(error)
          ? 'O aporte mudou. Feche a confirmação e confira a lista.'
          : 'Não foi possível cancelar o aporte. Tente novamente.',
      );
    } finally {
      setCancelling(false);
    }
  }

  return (
    <Stack useFlexGap spacing={2} sx={{ height: '100%' }}>
      <Typography
        ref={heading}
        tabIndex={-1}
        id="goal-contributions"
        component="h2"
        variant="button"
        sx={{ borderBottom: eoraTokens.summary.panelRule, pb: 1 }}
      >
        Aportes · {goal.name}
      </Typography>
      {result.status === 'loading' && <Typography role="status">Carregando aportes…</Typography>}
      {result.status === 'error' && (
        <Alert severity="error" action={<RetryButton headingId="goal-contributions" onRetry={retry} />}>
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
                sx={{
                  gap: 2,
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  flexWrap: 'wrap',
                  py: 2,
                  borderBottom: 1,
                  borderColor: 'divider',
                }}
              >
                <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
                  {contribution.transfer && (
                    <Typography component="time" dateTime={contribution.transfer.date} variant="amount" sx={{ mr: 3 }}>
                      {contribution.transfer.date.slice(5, 10).split('-').reverse().join('/')}
                    </Typography>
                  )}
                  <Typography
                    variant="amount"
                    sx={{ textDecoration: contribution.cancelledAt ? 'line-through' : undefined }}
                  >
                    {formatDecimalCurrency(contribution.amountDecimal)}
                  </Typography>
                  {contribution.transfer ? (
                    <Typography>Transferência vinculada: {savingsTransferLabel(contribution.transfer)}</Typography>
                  ) : (
                    <Typography color="text.secondary">Sem transferência vinculada</Typography>
                  )}
                </Box>
                {contribution.cancelledAt ? (
                  <Typography color="text.secondary">Cancelado</Typography>
                ) : (
                  <Stack direction="row" useFlexGap sx={{ gap: 1, flexWrap: 'wrap' }}>
                    <Button
                      onClick={(event) => {
                        returnFocusTo.current = event.currentTarget;
                        setDialog({ contribution });
                      }}
                    >
                      Corrigir aporte
                    </Button>
                    <Button
                      color="error"
                      onClick={(event) => {
                        returnFocusTo.current = event.currentTarget;
                        setCancellationError('');
                        setPendingCancellation(contribution);
                      }}
                    >
                      Cancelar aporte
                    </Button>
                  </Stack>
                )}
              </Stack>
            ))}
          </Stack>
        ))}
      <Stack
        direction={{ xs: 'column', sm: 'row' }}
        sx={{ mt: 'auto', pt: 3, alignItems: { xs: 'start', sm: 'end' }, gap: 2 }}
      >
        <Typography color="text.secondary" sx={{ fontStyle: 'italic', flex: 1 }}>
          Vincule o aporte a uma transferência própria para não duplicar a despesa.
        </Typography>
        <Button variant="contained" sx={{ flexShrink: 0 }} onClick={() => setDialog({})}>
          Novo aporte
        </Button>
      </Stack>
      {dialog && (
        <SavingsContributionForm
          contribution={dialog.contribution}
          onClose={() => setDialog(undefined)}
          onSave={async (id, request, version) => {
            await saveContribution(id, request, version);
            setDialog(undefined);
            onChanged('Aporte salvo.');
          }}
        />
      )}
      {pendingCancellation && (
        <ConfirmDialog
          open
          title="Cancelar aporte?"
          cancelLabel="Voltar"
          message={`O aporte de ${formatDecimalCurrency(pendingCancellation.amountDecimal)} deixará de contar para a meta “${goal.name}”.`}
          confirmLabel="Confirmar cancelamento"
          error={cancellationError}
          isConfirming={cancelling}
          onConfirm={() => void confirmCancellation()}
          onCancel={() => setPendingCancellation(undefined)}
        />
      )}
    </Stack>
  );
}

function GoalCard({
  goal,
  onEdit,
  expanded,
  onToggle,
}: {
  goal: SavingsGoal;
  onEdit(): void;
  expanded: boolean;
  onToggle(): void;
}) {
  const heading = useId();

  return (
    <FramedPanel labelledBy={heading}>
      <Stack spacing={2}>
        <Box sx={{ overflowWrap: 'anywhere' }}>
          <Box
            sx={{
              display: 'grid',
              gridTemplateColumns: {
                xs: 'minmax(0,auto) minmax(1em,1fr)',
                sm: 'minmax(0,auto) minmax(1em,1fr) minmax(0,auto)',
              },
              columnGap: 2,
              alignItems: 'baseline',
            }}
          >
            <Typography id={heading} component="h2" sx={{ fontSize: '1.35rem' }}>
              {goal.name}
            </Typography>
            <Box
              aria-hidden="true"
              sx={{ flex: 1, borderBottom: eoraTokens.summary.guideRule, borderColor: 'text.secondary' }}
            />
            <Typography variant="amount" sx={{ gridColumn: { xs: '1 / -1', sm: 'auto' } }}>
              {formatDecimalCurrency(goal.reservedAmountDecimal)} de {formatDecimalCurrency(goal.targetAmountDecimal)}
            </Typography>
          </Box>
          <Typography color="text.secondary" sx={{ fontStyle: 'italic' }}>
            Prazo em {goal.targetDate.split('-').reverse().join('/')}
          </Typography>
        </Box>
        <GoalProgress goal={goal} />
        <Stack direction="row" useFlexGap sx={{ gap: 2, flexWrap: 'wrap', justifyContent: 'flex-end' }}>
          <Button onClick={onToggle} aria-expanded={expanded}>
            {expanded ? 'Ocultar aportes' : 'Ver aportes'}
          </Button>
          <Button variant="outlined" onClick={onEdit}>
            Editar meta
          </Button>
        </Stack>
      </Stack>
    </FramedPanel>
  );
}

export function SavingsGoalsPage() {
  const { result, retry, saveGoal } = useSavingsGoals();
  const [dialog, setDialog] = useState<{ goal?: SavingsGoal }>();
  const [expandedId, setExpandedId] = useState<number>();
  const [notice, setNotice] = useState('');
  return (
    <Stack spacing={eoraTokens.layout.pageGap} sx={{ minWidth: 0 }}>
      <PageHeader
        actions={
          <Button
            variant="contained"
            onClick={() => {
              setNotice('');
              setDialog({});
            }}
          >
            <Box component="span" aria-hidden="true" sx={{ mr: 1 }}>
              +
            </Box>{' '}
            Nova meta
          </Button>
        }
      >
        <Typography id="savings-goals-title" tabIndex={-1} component="h1" variant="h1">
          Metas de economia
        </Typography>
      </PageHeader>
      {notice && (
        <Alert severity="success" role="status" onClose={() => setNotice('')}>
          {notice}
        </Alert>
      )}
      {result.status === 'loading' && <Typography role="status">Carregando metas…</Typography>}
      {result.status === 'error' && (
        <Alert severity="error" action={<RetryButton headingId="savings-goals-title" onRetry={retry} />}>
          Não foi possível carregar as metas.
        </Alert>
      )}
      {result.status === 'ready' &&
        (result.data.length === 0 ? (
          <Typography>Nenhuma meta cadastrada.</Typography>
        ) : (
          <Box
            sx={{
              display: 'grid',
              gap: 5,
              alignItems: 'start',
              gridTemplateColumns: { xs: 'minmax(0,1fr)', md: 'repeat(2,minmax(0,1fr))' },
            }}
          >
            {result.data.map((goal) => (
              <Fragment key={goal.id}>
                <Box
                  sx={{
                    minWidth: 0,
                    gridColumn: 1,
                    '& > section': { borderColor: expandedId === goal.id ? 'primary.main' : undefined },
                  }}
                >
                  <GoalCard
                    goal={goal}
                    expanded={expandedId === goal.id}
                    onToggle={() => setExpandedId(expandedId === goal.id ? undefined : goal.id)}
                    onEdit={() => {
                      setNotice('');
                      setDialog({ goal });
                    }}
                  />
                </Box>
                {expandedId === goal.id && (
                  <Box
                    sx={{
                      minWidth: 0,
                      gridColumn: { md: 2 },
                      gridRow: { md: `1 / span ${result.data.length}` },
                      alignSelf: 'stretch',
                      '& > section': { height: '100%' },
                    }}
                  >
                    <FramedPanel labelledBy="goal-contributions">
                      <Contributions
                        goal={goal}
                        onChanged={(message) => {
                          setNotice(message);
                          retry();
                        }}
                      />
                    </FramedPanel>
                  </Box>
                )}
              </Fragment>
            ))}
          </Box>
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
