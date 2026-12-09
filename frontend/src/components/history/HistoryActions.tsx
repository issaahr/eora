import { Button, Stack, Typography } from '@mui/material';
import type { Ref } from 'react';

import { eoraTokens } from '../../theme/eoraTokens';
import type { HistoryQuery } from '../../types/history';
import { MonthControls } from '../common/MonthControls';
import { PageHeader } from '../common/PageHeader';

export type HistoryPanel = 'actions' | 'filters' | null;

interface HistoryActionsProps {
  desktop: boolean;
  query: HistoryQuery;
  panel: HistoryPanel;
  accountsReady: boolean;
  categoriesReady: boolean;
  actionsButtonRef: Ref<HTMLButtonElement>;
  createCategoryButtonRef: Ref<HTMLButtonElement>;
  onPanelChange(panel: HistoryPanel): void;
  onMonthChange(month: string): void;
  onCreateEntry(): void;
  onToggleStricken(): void;
  onReviewCategories(): void;
  onCreateAccount(): void;
  onCreateCategory(): void;
}

export function HistoryActions({
  desktop,
  query,
  panel,
  accountsReady,
  categoriesReady,
  actionsButtonRef,
  createCategoryButtonRef,
  onPanelChange,
  onMonthChange,
  onCreateEntry,
  onToggleStricken,
  onReviewCategories,
  onCreateAccount,
  onCreateCategory,
}: HistoryActionsProps) {
  const reviewingCategories = query.pendingCategoryReview;
  return (
    <>
      <PageHeader
        actions={
          <>
            {desktop && <MonthControls month={query.month} onChange={onMonthChange} />}
            {!reviewingCategories && (
              <Button
                variant="contained"
                aria-haspopup="dialog"
                disabled={!accountsReady}
                startIcon={<span aria-hidden="true">+</span>}
                onClick={onCreateEntry}
              >
                Novo lançamento
              </Button>
            )}
          </>
        }
      >
        <Typography variant="h1" component="h1">
          Livro-caixa
        </Typography>
      </PageHeader>
      <Stack spacing={2}>
        {!desktop && (
          <>
            <MonthControls fullMonth month={query.month} onChange={onMonthChange} />
            <Stack direction="row" sx={{ justifyContent: 'space-between' }}>
              <Button
                variant="outlined"
                aria-expanded={panel === 'filters'}
                onClick={() => onPanelChange(panel === 'filters' ? null : 'filters')}
              >
                Filtros
                {query.accountId || query.category !== null || query.type !== null ? ' · ativos' : ''}
              </Button>
              <Button
                ref={actionsButtonRef}
                variant="outlined"
                aria-expanded={panel === 'actions'}
                onClick={() => onPanelChange(panel === 'actions' ? null : 'actions')}
              >
                Ações
              </Button>
            </Stack>
          </>
        )}
        {(desktop || panel === 'actions') && (
          <Stack
            direction="row"
            useFlexGap
            sx={{
              display: { xs: 'grid', sm: 'flex' },
              gridTemplateColumns: 'repeat(2,minmax(0,1fr))',
              gap: 2,
              flexWrap: 'wrap',
            }}
          >
            <Button
              variant={query.stricken ? 'contained' : 'outlined'}
              aria-pressed={!!query.stricken}
              onClick={onToggleStricken}
            >
              Lançamentos riscados
            </Button>
            <Button
              variant={reviewingCategories ? 'contained' : 'outlined'}
              aria-pressed={reviewingCategories}
              sx={{ minHeight: { xs: eoraTokens.touchTarget } }}
              onClick={onReviewCategories}
            >
              Revisar classificações
            </Button>
            <Button variant="outlined" aria-haspopup="dialog" disabled={!accountsReady} onClick={onCreateAccount}>
              Nova conta
            </Button>
            <Button
              ref={createCategoryButtonRef}
              variant="outlined"
              aria-haspopup="dialog"
              disabled={!categoriesReady}
              onClick={onCreateCategory}
            >
              Nova categoria
            </Button>
          </Stack>
        )}
      </Stack>
    </>
  );
}
