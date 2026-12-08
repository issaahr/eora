import { Alert, Box, Button, CircularProgress, Stack, Typography, useMediaQuery, useTheme } from '@mui/material';
import { useEffect, useRef, useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';

import { ConfirmDialog } from '../components/common/ConfirmDialog';
import { FramedPanel } from '../components/common/FramedPanel';
import { MonthControls } from '../components/common/MonthControls';
import { RetryButton } from '../components/common/RetryButton';
import { CategoryLimitFormDialog } from '../components/limits/CategoryLimitFormDialog';
import { CategoryLimitList } from '../components/limits/CategoryLimitList';
import { useCategoryLimits } from '../hooks/useCategoryLimits';
import { useReportingMonth } from '../hooks/useReportingMonth';
import { isCategoryLimitConflict, isStaleCategoryLimit } from '../services/categoryLimitService';
import type { CategoryLimitUsage } from '../types/categoryLimit';
import { monthLabel } from '../utils/calendar';
import { monthlyLink } from '../utils/reportingMonth';

type LimitDialog =
  { type: 'create'; refreshOnClose?: boolean } | { type: 'edit' | 'remove'; limit: CategoryLimitUsage };

export function CategoryLimitsPage() {
  const desktop = useMediaQuery(useTheme().breakpoints.up('md'), { noSsr: true });
  const { month, setMonth } = useReportingMonth();
  const { usage, catalog, retryUsage, retryCatalog, saveLimit, removeLimit } = useCategoryLimits(month);
  const [dialog, setDialog] = useState<LimitDialog>();
  const [removing, setRemoving] = useState(false);
  const [removeError, setRemoveError] = useState<string>();
  const title = useRef<HTMLHeadingElement>(null);
  const restoreFocus = useRef(false);
  const items = usage.status === 'ready' ? usage.data.items : [];
  const usedCategories = new Set(items.map(({ categoryId }) => categoryId));
  const available = catalog.status === 'ready' ? catalog.data.filter(({ id }) => !usedCategories.has(id)) : [];

  useEffect(() => {
    if (restoreFocus.current && !dialog) {
      restoreFocus.current = false;
      title.current?.focus();
    }
  }, [dialog]);

  function closeDialog() {
    if (dialog?.type === 'create' && dialog.refreshOnClose) {
      restoreFocus.current = true;
      retryUsage();
    }
    setDialog(undefined);
    setRemoveError(undefined);
  }

  async function confirmRemoval() {
    if (dialog?.type !== 'remove' || removing) return;

    setRemoving(true);
    setRemoveError(undefined);
    try {
      await removeLimit(dialog.limit);
      restoreFocus.current = true;
      closeDialog();
    } catch (error) {
      const stale = isStaleCategoryLimit(error);
      restoreFocus.current = stale;
      setRemoveError(
        stale
          ? 'O teto mudou em outra sessão. Feche a confirmação e confira a lista atualizada.'
          : 'Não foi possível excluir o teto mensal. Tente novamente.',
      );
    } finally {
      setRemoving(false);
    }
  }

  return (
    <Stack spacing={5}>
      <Stack
        component="header"
        direction={{ xs: 'column', sm: 'row' }}
        sx={{ justifyContent: 'space-between', alignItems: { sm: 'center' }, gap: 3 }}
      >
        <Stack direction="row" useFlexGap sx={{ alignItems: 'center', flexWrap: 'wrap', gap: 2 }}>
          <Button component={RouterLink} to={monthlyLink('/summary', month)}>
            ‹ Resumo
          </Button>
          <Typography ref={title} tabIndex={-1} id="category-limits-title" component="h1" variant="h1">
            Limites de {monthLabel(month)}
          </Typography>
        </Stack>
        <Stack direction="row" useFlexGap sx={{ gap: 2, flexWrap: 'wrap', alignItems: 'center' }}>
          <MonthControls month={month} onChange={setMonth} />
          <Button
            variant="contained"
            disabled={!!dialog || usage.status !== 'ready' || available.length === 0}
            onClick={() => setDialog({ type: 'create' })}
          >
            <Box component="span" aria-hidden="true" sx={{ mr: 1 }}>
              +
            </Box>{' '}
            Novo limite
          </Button>
        </Stack>
      </Stack>
      <Box
        sx={{
          display: 'grid',
          alignItems: 'start',
          gap: 6,
          gridTemplateColumns:
            desktop && (dialog?.type === 'create' || dialog?.type === 'edit')
              ? 'minmax(0, 2fr) minmax(0,1fr)'
              : 'minmax(0,1fr)',
        }}
      >
        <FramedPanel labelledBy="category-limits-title">
          <Stack spacing={4}>
            {catalog.status === 'error' && (
              <Alert
                severity="error"
                action={
                  <RetryButton headingId="category-limits-title" onRetry={retryCatalog}>
                    Recarregar categorias
                  </RetryButton>
                }
              >
                Não foi possível carregar as categorias.
              </Alert>
            )}
            {usage.status === 'loading' && (
              <Stack role="status" direction="row" sx={{ alignItems: 'center', gap: 3 }}>
                <CircularProgress size="1em" aria-hidden="true" />
                <Typography>Carregando limites do mês…</Typography>
              </Stack>
            )}
            {usage.status === 'error' && (
              <Alert severity="error" action={<RetryButton headingId="category-limits-title" onRetry={retryUsage} />}>
                Não foi possível carregar os limites do mês.
              </Alert>
            )}
            {usage.status === 'ready' && (
              <>
                {items.length > 0 ? (
                  <CategoryLimitList
                    disabled={!!dialog}
                    items={items}
                    onEdit={(limit) => setDialog({ type: 'edit', limit })}
                    onRemove={(limit) => setDialog({ type: 'remove', limit })}
                  />
                ) : (
                  <Typography role="status">Nenhum teto mensal cadastrado.</Typography>
                )}
                {items.length > 0 && (
                  <Typography variant="body2" color="text.secondary" sx={{ fontStyle: 'italic' }}>
                    O consumo reinicia a cada mês. O teto se repete todos os meses.
                  </Typography>
                )}
                {catalog.status === 'ready' && available.length === 0 && (
                  <Typography color="text.secondary">
                    {catalog.data.length === 0
                      ? 'Crie uma categoria no Livro-caixa para definir um teto.'
                      : 'Todas as categorias já têm um teto mensal.'}
                  </Typography>
                )}
              </>
            )}
          </Stack>
        </FramedPanel>
        {(dialog?.type === 'create' || dialog?.type === 'edit') && (
          <CategoryLimitFormDialog
            inline={desktop}
            key={dialog.type === 'edit' ? dialog.limit.categoryId : 'create'}
            categories={available}
            limit={dialog.type === 'edit' ? dialog.limit : undefined}
            onClose={closeDialog}
            onSave={async (request) => {
              try {
                await saveLimit(request, dialog.type === 'edit' ? dialog.limit.version : undefined);
              } catch (error) {
                if (dialog.type === 'create' && isCategoryLimitConflict(error)) {
                  setDialog({ ...dialog, refreshOnClose: true });
                } else {
                  restoreFocus.current = dialog.type === 'edit' && isStaleCategoryLimit(error);
                }
                throw error;
              }
              restoreFocus.current = true;
              setDialog(undefined);
            }}
          />
        )}
      </Box>
      {dialog?.type === 'remove' && (
        <ConfirmDialog
          open
          title="Excluir limite?"
          message={`Remover o teto mensal de ${dialog.limit.categoryName}? A exclusão vale para todos os meses.`}
          confirmLabel="Excluir limite"
          isConfirming={removing}
          error={removeError}
          onConfirm={() => void confirmRemoval()}
          onCancel={closeDialog}
        />
      )}
    </Stack>
  );
}
