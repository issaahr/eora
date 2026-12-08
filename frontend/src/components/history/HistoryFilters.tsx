import { MenuItem, Paper, TextField } from '@mui/material';

import type { Account, Category, CategoryFilter, HistoryQuery } from '../../types/history';
import { categoryLabel, uncategorizedLabel } from '../../types/history';
import { TransactionType, transactionTypeLabels } from '../../types/transaction';
import { MonthField } from '../common/MonthField';

interface HistoryFiltersProps {
  query: HistoryQuery;
  accounts: Account[];
  categories: Category[];
  accountsReady: boolean;
  categoriesReady: boolean;
  onMonthChange?(month: string): void;
  onAccountChange(accountId: number | null): void;
  onTypeChange(type: TransactionType | null): void;
  onCategoryChange(category: CategoryFilter): void;
}

export function HistoryFilters({
  query,
  accounts,
  categories,
  accountsReady,
  categoriesReady,
  onMonthChange,
  onAccountChange,
  onTypeChange,
  onCategoryChange,
}: HistoryFiltersProps) {
  return (
    <Paper
      component="section"
      aria-label="Filtros do histórico"
      variant="outlined"
      sx={{
        gridArea: 'filters',
        p: 3,
        borderColor: 'text.primary',
        display: 'grid',
        gap: 3,
        gridTemplateColumns: { xs: 'minmax(0,1fr)', sm: 'repeat(2,minmax(0,1fr))', md: 'minmax(0,1fr)' },
        '& .MuiFormControl-root': { minWidth: 0 },
      }}
    >
      {onMonthChange && <MonthField month={query.month} onChange={onMonthChange} />}
      <TextField
        select
        label="Filtrar por conta"
        slotProps={{ select: { displayEmpty: true }, inputLabel: { shrink: true } }}
        value={query.accountId ?? ''}
        disabled={!accountsReady}
        onChange={(event) => onAccountChange(event.target.value === '' ? null : Number(event.target.value))}
        fullWidth
      >
        <MenuItem value="">Todas as contas</MenuItem>
        {accounts.map((account) => (
          <MenuItem key={account.id} value={account.id}>
            {account.name}
          </MenuItem>
        ))}
      </TextField>
      {!query.pendingCategoryReview && (
        <>
          <TextField
            select
            label="Filtrar por tipo"
            slotProps={{ select: { displayEmpty: true }, inputLabel: { shrink: true } }}
            value={query.type ?? ''}
            onChange={(event) => onTypeChange(event.target.value === '' ? null : Number(event.target.value))}
            fullWidth
          >
            <MenuItem value="">Todos os tipos</MenuItem>
            {Object.entries(transactionTypeLabels).map(([type, label]) => (
              <MenuItem key={type} value={type}>
                {label}
              </MenuItem>
            ))}
          </TextField>
          <TextField
            select
            label="Filtrar por categoria"
            slotProps={{ select: { displayEmpty: true }, inputLabel: { shrink: true } }}
            value={categoriesReady ? (query.category ?? '') : ''}
            disabled={!categoriesReady}
            onChange={({ target: { value } }) => {
              if (value === 'uncategorized') onCategoryChange(value);
              else onCategoryChange(value === '' ? null : Number(value));
            }}
            fullWidth
          >
            <MenuItem value="">Todas as categorias</MenuItem>
            <MenuItem value="uncategorized">{uncategorizedLabel}</MenuItem>
            {typeof query.category === 'number' && !categories.some((category) => category.id === query.category) && (
              <MenuItem value={query.category} disabled>
                Categoria indisponível
              </MenuItem>
            )}
            {categories.map((category) => (
              <MenuItem key={category.id} value={category.id} sx={{ whiteSpace: 'normal', overflowWrap: 'anywhere' }}>
                {categoryLabel(category.name)}
              </MenuItem>
            ))}
          </TextField>
        </>
      )}
    </Paper>
  );
}
