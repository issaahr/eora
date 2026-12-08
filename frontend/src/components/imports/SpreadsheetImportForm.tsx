import {
  Alert,
  Box,
  Button,
  CircularProgress,
  Link,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import { Fragment, useId, useRef } from 'react';
import { Link as RouterLink } from 'react-router-dom';

import { type AccountChoice, useSpreadsheetImport } from '../../hooks/useSpreadsheetImport';
import type { Account } from '../../types/history';
import type {
  ImportBatchDetail,
  SpreadsheetAccountKind,
  SpreadsheetMappingMode,
  SpreadsheetRowPreview,
} from '../../types/imports';
import { formatDecimalCurrency } from '../../utils/currency';

const labels: Record<string, string> = {
  linha: 'Linha',
  data: 'Data',
  valor: 'Valor',
  descricao: 'Descrição',
  tipo: 'Tipo',
  conta: 'Conta',
  vencimento_fatura: 'Vencimento da fatura',
  operacao: 'Operação',
};

const progressLabel = {
  inspect: 'Lendo planilha…',
  preview: 'Validando linhas…',
  confirm: 'Processando lote…',
};

function AccountFields({
  label,
  accounts,
  value,
  onChange,
}: {
  label?: string;
  accounts: Account[];
  value: AccountChoice;
  onChange: (choice: AccountChoice) => void;
}) {
  const id = useId();
  return (
    <Stack component="fieldset" spacing={2} sx={{ border: 0, minWidth: 0, p: 0, m: 0 }}>
      {label !== undefined && (
        <Typography component="legend" sx={{ fontWeight: 'medium', overflowWrap: 'anywhere', mb: 1 }}>
          {label}
        </Typography>
      )}
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
        <TextField
          id={`${id}-account`}
          label="Conta de destino"
          select
          fullWidth
          value={value.accountId}
          onChange={(event) => onChange({ ...value, accountId: event.target.value })}
          slotProps={{ select: { native: true }, inputLabel: { shrink: true } }}
        >
          <option value="">{label === undefined ? 'Selecione uma conta' : 'Sem vínculo'}</option>
          {accounts.map((account) => (
            <option key={account.id} value={account.id}>
              {account.name}
            </option>
          ))}
        </TextField>
        <TextField
          id={`${id}-kind`}
          label="Tipo da conta"
          select
          fullWidth
          disabled={!value.accountId}
          value={value.kind}
          onChange={(event) => onChange({ ...value, kind: event.target.value as SpreadsheetAccountKind | '' })}
          slotProps={{ select: { native: true }, inputLabel: { shrink: true } }}
        >
          <option value="">Selecione o tipo</option>
          <option value="BankAccount">Conta bancária</option>
          <option value="CreditCard">Cartão de crédito</option>
        </TextField>
      </Stack>
    </Stack>
  );
}

function PreviewRows({ rows }: { rows: SpreadsheetRowPreview[] }) {
  const compact = useMediaQuery(useTheme().breakpoints.down('sm'));
  return (
    <Table
      size="small"
      aria-label="Linhas da prévia"
      sx={{
        tableLayout: 'fixed',
        border: 2,
        borderColor: 'text.primary',
        '& td, & th': { px: { xs: 1, sm: 2 }, py: 1, overflowWrap: 'anywhere' },
      }}
    >
      <TableHead>
        <TableRow>
          <TableCell sx={{ width: { xs: '3.4rem', sm: '11%' } }}>Linha</TableCell>
          <TableCell sx={{ width: { xs: '35%', sm: '24%' } }}>Valor</TableCell>
          <TableCell>Descrição</TableCell>
          {!compact && <TableCell sx={{ width: '24%' }}>Vencimento</TableCell>}
        </TableRow>
      </TableHead>
      <TableBody>
        {rows.map((row) => (
          <Fragment key={row.number}>
            <TableRow>
              <TableCell component="th" scope="row">
                {row.number}
              </TableCell>
              <TableCell>
                {row.amountDecimal === null ? row.cells.valor : formatDecimalCurrency(row.amountDecimal)}
              </TableCell>
              <TableCell>
                {row.cells.descricao}
                <Typography component="span" variant="body2" color="text.secondary" sx={{ display: 'block' }}>
                  {[row.cells.data, row.cells.tipo, row.accountName ?? row.cells.conta].filter(Boolean).join(' · ')}
                </Typography>
                {compact && row.cells.vencimento_fatura && (
                  <Typography variant="body2" color="text.secondary">
                    Vencimento: {row.cells.vencimento_fatura}
                  </Typography>
                )}
              </TableCell>
              {!compact && <TableCell>{row.cells.vencimento_fatura || '—'}</TableCell>}
            </TableRow>
            {Object.entries(row.errors).map(([field, error]) => (
              <TableRow key={field}>
                <TableCell colSpan={compact ? 3 : 4}>
                  <Alert severity="error">
                    Linha {row.number} · {labels[field] ?? field} — {error}
                  </Alert>
                </TableCell>
              </TableRow>
            ))}
            {row.warning && (
              <TableRow>
                <TableCell colSpan={compact ? 3 : 4}>
                  <Alert severity="warning">{row.warning}</Alert>
                </TableCell>
              </TableRow>
            )}
          </Fragment>
        ))}
      </TableBody>
    </Table>
  );
}

export function SpreadsheetImportForm({ onImported }: { onImported: (batch: ImportBatchDetail) => void }) {
  const flow = useSpreadsheetImport();
  const fileInput = useRef<HTMLInputElement>(null);
  const id = useId();
  const busy = flow.pending !== undefined;
  const accounts = Array.isArray(flow.accounts) ? flow.accounts : undefined;
  const tableReady = flow.inspection && (flow.inspection.sheets.length === 0 || flow.inspection.sheet !== null);
  const count = flow.preview?.acceptedCount ?? 0;

  return (
    <Stack component="section" id="spreadsheet-import" spacing={3} aria-label="Importar planilha" aria-busy={busy}>
      <Stack component="fieldset" disabled={busy} spacing={2} sx={{ border: 0, minWidth: 0, p: 0, m: 0 }}>
        <Box
          sx={{
            display: 'grid',
            gridTemplateColumns: {
              xs: 'minmax(0,1fr)',
              sm:
                flow.inspection && flow.inspection.sheets.length > 1 ? 'minmax(0,2fr) minmax(0,1fr)' : 'minmax(0,1fr)',
            },
            gap: 3,
            alignItems: 'end',
          }}
        >
          <Box>
            <Typography component="label" variant="button" htmlFor={`${id}-file`}>
              Arquivo CSV ou XLSX
            </Typography>
            <Box
              sx={{
                position: 'relative',
                display: 'flex',
                alignItems: 'center',
                minHeight: 44,
                overflowWrap: 'anywhere',
                border: 2,
                borderColor: 'text.primary',
                px: 3,
                '&:focus-within': { outline: '3px solid', outlineColor: 'primary.main', outlineOffset: 2 },
              }}
            >
              <Typography aria-hidden="true">{flow.file?.name ?? 'Escolher arquivo'}</Typography>
              <Box
                component="input"
                id={`${id}-file`}
                ref={fileInput}
                type="file"
                accept=".csv,.xlsx"
                onChange={(event) => flow.chooseFile(event.currentTarget.files?.[0])}
                sx={{ position: 'absolute', inset: 0, width: '100%', height: '100%', opacity: 0, cursor: 'pointer' }}
              />
            </Box>
          </Box>
          {flow.inspection && flow.inspection.sheets.length > 1 && (
            <TextField
              id={`${id}-sheet`}
              label="Aba do Excel"
              select
              value={flow.sheet ?? ''}
              onChange={(event) => {
                if (event.target.value) void flow.inspect(event.target.value);
              }}
              slotProps={{ select: { native: true }, inputLabel: { shrink: true } }}
            >
              <option value="" disabled>
                Selecione uma aba
              </option>
              {flow.inspection.sheets.map((sheet) => (
                <option key={sheet} value={sheet}>
                  {sheet}
                </option>
              ))}
            </TextField>
          )}
        </Box>
        <Typography variant="body2" color="text.secondary">
          Sem planilha? Baixe o modelo em{' '}
          <Link aria-label="Baixar modelo Excel" href={`${import.meta.env.BASE_URL}modelo-importacao.xlsx`} download>
            xlsx
          </Link>{' '}
          ou{' '}
          <Link aria-label="Baixar modelo CSV" href={`${import.meta.env.BASE_URL}modelo-importacao.csv`} download>
            csv
          </Link>
          .
        </Typography>
        <Stack direction="row" sx={{ flexWrap: 'wrap' }}>
          {flow.file && (
            <Button
              sx={{ alignSelf: 'flex-start' }}
              onClick={() => {
                if (fileInput.current) {
                  fileInput.current.value = '';
                  fileInput.current.focus();
                }
                flow.chooseFile(undefined);
              }}
            >
              Limpar arquivo
            </Button>
          )}
          {flow.file && !flow.inspection && (
            <Button sx={{ alignSelf: { sm: 'flex-start' } }} variant="outlined" onClick={() => void flow.inspect()}>
              Ler arquivo
            </Button>
          )}
        </Stack>
        {tableReady && flow.inspection?.rowCount === 0 && (
          <Typography role="status">A planilha está sem movimentos.</Typography>
        )}
        {tableReady && flow.inspection && flow.inspection.rowCount > 0 && (
          <>
            {flow.accounts === undefined && <Typography role="status">Carregando contas…</Typography>}
            {flow.accounts === 'error' && (
              <Alert severity="error" action={<Button onClick={flow.retryAccounts}>Tentar novamente</Button>}>
                Não foi possível carregar as contas.
              </Alert>
            )}
            {accounts?.length === 0 && (
              <Alert
                severity="info"
                action={
                  <Button component={RouterLink} to="/history">
                    Abrir Livro-caixa
                  </Button>
                }
              >
                Cadastre uma conta no Livro-caixa para importar.
              </Alert>
            )}
            {accounts && accounts.length > 0 && (
              <>
                {flow.inspection.hasAccountColumn && flow.inspection.accountLabels.length > 0 && (
                  <TextField
                    id={`${id}-mode`}
                    label="Como vincular as contas"
                    select
                    value={flow.mode}
                    onChange={(event) => flow.chooseMode(event.target.value as SpreadsheetMappingMode)}
                    slotProps={{ select: { native: true }, inputLabel: { shrink: true } }}
                  >
                    <option value="SingleAccount">Usar uma conta para todas as linhas</option>
                    <option value="AccountColumn">Mapear os valores da coluna conta</option>
                  </TextField>
                )}
                {flow.mode === 'SingleAccount' ? (
                  <AccountFields
                    accounts={accounts}
                    value={flow.choice()}
                    onChange={(value) => flow.chooseAccount(undefined, value)}
                  />
                ) : (
                  flow.inspection.accountLabels.map((label) => (
                    <AccountFields
                      key={label}
                      label={label}
                      accounts={accounts}
                      value={flow.choice(label)}
                      onChange={(value) => flow.chooseAccount(label, value)}
                    />
                  ))
                )}
                <Button
                  sx={{ alignSelf: { sm: 'flex-start' } }}
                  variant="outlined"
                  onClick={() => void flow.generatePreview()}
                >
                  Gerar prévia
                </Button>
              </>
            )}
          </>
        )}

        {flow.preview && (
          <Stack spacing={2}>
            <Typography component="h3" variant="button">
              Prévia da importação
            </Typography>
            {flow.preview.incomplete && (
              <Alert severity="error">
                A prévia está incompleta. Corrija as aspas indicadas no arquivo e gere outra prévia.
              </Alert>
            )}
            <Typography role="status">
              {count} de {flow.preview.rows.length} linhas aptas para o lote. Linhas com erro ficam fora da importação.
            </Typography>
            <PreviewRows rows={flow.preview.rows} />
            <Button
              variant="contained"
              disabled={!flow.preview.previewToken}
              sx={{ alignSelf: { sm: 'flex-start' } }}
              onClick={() =>
                void flow.confirm().then((batch) => {
                  if (batch) onImported(batch);
                })
              }
            >
              {count === 1 ? 'Confirmar 1 linha' : `Confirmar ${count} linhas`}
            </Button>
          </Stack>
        )}
        <Typography variant="body2" color="text.secondary">
          Marque pagamentos de fatura como pagamento_fatura na coluna operacao. Exclua transferências entre contas
          próprias.
        </Typography>
      </Stack>
      {flow.pending && (
        <Stack role="status" direction="row" spacing={2} sx={{ alignItems: 'center' }}>
          <CircularProgress size="1em" aria-hidden="true" />
          <Typography>{progressLabel[flow.pending]}</Typography>
        </Stack>
      )}
      {flow.error && <Alert severity="error">{flow.error}</Alert>}
    </Stack>
  );
}
