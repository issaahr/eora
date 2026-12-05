import {
  Box,
  Button,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  Typography,
  useMediaQuery,
  useTheme,
} from '@mui/material';

import type { CategoryLimitUsage } from '../../types/categoryLimit';
import { formatDecimalCurrency } from '../../utils/currency';
import { LimitConsumption } from './LimitConsumption';

const columns = [
  { field: 'amountDecimal', label: 'Teto mensal' },
  { field: 'spentDecimal', label: 'Gasto' },
] as const;

interface LimitActionsProps {
  disabled: boolean;
  limit: CategoryLimitUsage;
  onEdit(limit: CategoryLimitUsage): void;
  onRemove(limit: CategoryLimitUsage): void;
}

function LimitActions({ disabled, limit, onEdit, onRemove }: LimitActionsProps) {
  const name = limit.categoryName;
  return (
    <Stack direction="row" sx={{ flexWrap: 'wrap', justifyContent: { xs: 'start', md: 'end' }, gap: 1 }}>
      <Button
        variant="outlined"
        disabled={disabled}
        aria-label={`Editar limite de ${name}`}
        onClick={() => onEdit(limit)}
      >
        ✎
      </Button>
      <Button
        disabled={disabled}
        variant="outlined"
        aria-label={`Excluir limite de ${name}`}
        onClick={() => onRemove(limit)}
      >
        ×
      </Button>
    </Stack>
  );
}

function LimitAmount({ value }: { value: string }) {
  return (
    <Typography component="span" variant="amount" sx={{ overflowWrap: 'anywhere' }}>
      {formatDecimalCurrency(value)}
    </Typography>
  );
}

function LimitSituation({ limit }: { limit: CategoryLimitUsage }) {
  const exceeded = limit.exceededDecimal !== '0.00';
  return (
    <Typography color={exceeded ? 'warning.main' : 'text.primary'}>
      {exceeded ? 'Excedente' : 'Restante'}{' '}
      {formatDecimalCurrency(exceeded ? limit.exceededDecimal : limit.remainingDecimal)}
    </Typography>
  );
}

interface CategoryLimitListProps extends Omit<LimitActionsProps, 'limit'> {
  items: CategoryLimitUsage[];
}

export function CategoryLimitList({ items, ...actions }: CategoryLimitListProps) {
  const theme = useTheme();
  const desktop = useMediaQuery(theme.breakpoints.up('md'), { noSsr: true });

  if (desktop) {
    return (
      <Table
        aria-label="Limites por categoria"
        sx={{
          tableLayout: 'fixed',
          overflowWrap: 'anywhere',
          '& .MuiTableCell-root': { px: 2 },
          '& .MuiButton-root': { whiteSpace: 'nowrap', px: 1, minWidth: 44 },
        }}
      >
        <TableHead>
          <TableRow>
            <TableCell>Categoria</TableCell>
            <TableCell align="right">Teto</TableCell>
            <TableCell>Consumo</TableCell>
            <TableCell align="right">Gasto</TableCell>
            <TableCell align="right">Situação</TableCell>
            <TableCell align="right">Ações</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {items.map((limit) => (
            <TableRow key={limit.categoryId}>
              <TableCell component="th" scope="row">
                {limit.categoryName}
              </TableCell>
              <TableCell align="right">
                <LimitAmount value={limit.amountDecimal} />
              </TableCell>
              <TableCell>
                <LimitConsumption limit={limit} />
              </TableCell>
              <TableCell align="right">
                <LimitAmount value={limit.spentDecimal} />
              </TableCell>
              <TableCell align="right">
                <LimitSituation limit={limit} />
              </TableCell>
              <TableCell>
                <LimitActions limit={limit} {...actions} />
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    );
  }

  return (
    <Stack component="ul" aria-label="Limites por categoria" spacing={4} sx={{ m: 0, p: 0, listStyle: 'none' }}>
      {items.map((limit) => (
        <Stack
          key={limit.categoryId}
          component="li"
          spacing={2}
          sx={{ borderTop: 1, borderColor: 'divider', pt: 3, overflowWrap: 'anywhere' }}
        >
          <Typography component="h2" variant="h2">
            {limit.categoryName}
          </Typography>
          <LimitConsumption limit={limit} />
          <Box component="dl" sx={{ display: 'grid', gridTemplateColumns: 'repeat(2, minmax(0, 1fr))', gap: 2, m: 0 }}>
            {columns.map(({ field, label }) => (
              <Box key={field}>
                <Typography component="dt" color="text.secondary">
                  {label}
                </Typography>
                <Box component="dd" sx={{ m: 0 }}>
                  <LimitAmount value={limit[field]} />
                </Box>
              </Box>
            ))}
          </Box>
          <LimitSituation limit={limit} />
          <LimitActions limit={limit} {...actions} />
        </Stack>
      ))}
    </Stack>
  );
}
