import { Alert, Box, Button, CircularProgress, Divider, Stack, TextField, Typography } from '@mui/material';
import { useId, useRef } from 'react';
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
  return (
    <Stack component="ul" spacing={2} sx={{ listStyle: 'none', p: 0, m: 0 }}>
      {rows.map((row) => {
        const issues = Object.entries(row.errors);
        const amount = row.amountDecimal === null ? row.cells.valor : formatDecimalCurrency(row.amountDecimal);
        const details = [row.cells.data, amount, row.cells.tipo, row.accountName ?? row.cells.conta].filter(Boolean);
        return (
          <Stack component="li" key={row.number} spacing={1} sx={{ overflowWrap: 'anywhere' }}>
            <Divider />
            <Typography sx={{ fontWeight: 'medium' }}>
              Linha {row.number}
              {row.cells.descricao ? ` · ${row.cells.descricao}` : ''}
            </Typography>
            {details.length > 0 && <Typography color="text.secondary">{details.join(' · ')}</Typography>}
            {row.cells.vencimento_fatura && (
              <Typography color="text.secondary">Vencimento da fatura {row.cells.vencimento_fatura}</Typography>
            )}
            {issues.map(([field, error]) => (
              <Typography key={field} color="error.main">
                {labels[field] ?? field} — {error}
              </Typography>
            ))}
            {row.warning && <Typography color="warning.main">{row.warning}</Typography>}
          </Stack>
        );
      })}
    </Stack>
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
        <Typography component="label" htmlFor={`${id}-file`}>
          Arquivo CSV ou XLSX
        </Typography>
        <Box
          component="input"
          id={`${id}-file`}
          ref={fileInput}
          type="file"
          accept=".csv,.xlsx"
          onChange={(event) => flow.chooseFile(event.currentTarget.files?.[0])}
          sx={{ maxWidth: '100%' }}
        />
        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
          <Button component="a" href={`${import.meta.env.BASE_URL}modelo-importacao.xlsx`} download>
            Baixar modelo Excel
          </Button>
          <Button component="a" href={`${import.meta.env.BASE_URL}modelo-importacao.csv`} download>
            Baixar modelo CSV
          </Button>
        </Stack>
        <Typography color="text.secondary">
          Marque pagamentos de fatura como pagamento_fatura na coluna operacao. Exclua transferências entre contas
          próprias.
        </Typography>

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
            <Typography component="h3" variant="h2">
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
