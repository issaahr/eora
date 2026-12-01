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

const columns = [
  { field: 'amountDecimal', label: 'Teto' },
  { field: 'spentDecimal', label: 'Gasto' },
  { field: 'remainingDecimal', label: 'Restante' },
  { field: 'exceededDecimal', label: 'Excedente' },
] as const;

interface LimitActionsProps {
  limit: CategoryLimitUsage;
  onEdit(limit: CategoryLimitUsage): void;
  onRemove(limit: CategoryLimitUsage): void;
}

function LimitActions({ limit, onEdit, onRemove }: LimitActionsProps) {
  const name = limit.categoryName;
  return (
    <Stack direction="row" sx={{ flexWrap: 'wrap', justifyContent: { xs: 'start', md: 'end' }, gap: 1 }}>
      <Button aria-label={`Editar limite de ${name}`} onClick={() => onEdit(limit)}>
        Editar
      </Button>
      <Button color="error" aria-label={`Excluir limite de ${name}`} onClick={() => onRemove(limit)}>
        Excluir
      </Button>
    </Stack>
  );
}

function LimitAmount({ value, exceeded }: { value: string; exceeded: boolean }) {
  return (
    <Typography
      component="span"
      variant="amount"
      color={exceeded && value !== '0.00' ? 'error.main' : 'text.primary'}
      sx={{ overflowWrap: 'anywhere' }}
    >
      {formatDecimalCurrency(value)}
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
      <Table aria-label="Limites por categoria" sx={{ tableLayout: 'fixed', overflowWrap: 'anywhere' }}>
        <TableHead>
          <TableRow>
            <TableCell>Categoria</TableCell>
            {columns.map(({ field, label }) => (
              <TableCell key={field} align="right">
                {label}
              </TableCell>
            ))}
            <TableCell align="right">Ações</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {items.map((limit) => (
            <TableRow key={limit.categoryId}>
              <TableCell component="th" scope="row">
                {limit.categoryName}
              </TableCell>
              {columns.map(({ field }) => (
                <TableCell key={field} align="right">
                  <LimitAmount value={limit[field]} exceeded={field === 'exceededDecimal'} />
                </TableCell>
              ))}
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
          <Box component="dl" sx={{ display: 'grid', gridTemplateColumns: 'repeat(2, minmax(0, 1fr))', gap: 2, m: 0 }}>
            {columns.map(({ field, label }) => (
              <Box key={field}>
                <Typography component="dt" color="text.secondary">
                  {label}
                </Typography>
                <Box component="dd" sx={{ m: 0 }}>
                  <LimitAmount value={limit[field]} exceeded={field === 'exceededDecimal'} />
                </Box>
              </Box>
            ))}
          </Box>
          <LimitActions limit={limit} {...actions} />
        </Stack>
      ))}
    </Stack>
  );
}
