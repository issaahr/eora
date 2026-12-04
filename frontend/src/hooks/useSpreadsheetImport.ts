import { useEffect, useState } from 'react';

import { spreadsheetFileSchema, spreadsheetMappingSchema } from '../schemas/spreadsheetImportSchema';
import { readApiFailure } from '../services/apiFailure';
import { historyService } from '../services/historyService';
import { importService } from '../services/importService';
import type { Account } from '../types/history';
import type {
  SpreadsheetAccountKind,
  SpreadsheetInspection,
  SpreadsheetMapping,
  SpreadsheetMappingMode,
  SpreadsheetPreview,
} from '../types/imports';

export interface AccountChoice {
  accountId: string;
  kind: SpreadsheetAccountKind | '';
}

interface ConfirmablePreview {
  result: SpreadsheetPreview;
  mapping: SpreadsheetMapping;
}

const emptyChoice: AccountChoice = { accountId: '', kind: '' };

function message(error: unknown, fallback: string) {
  const failure = readApiFailure(error);
  if (failure.status === 413) return 'O arquivo e o mapeamento excedem o tamanho permitido.';
  return failure.detail || fallback;
}

export function useSpreadsheetImport() {
  const [accounts, setAccounts] = useState<Account[] | 'error'>();
  const [accountsRevision, setAccountsRevision] = useState(0);
  const [file, setFile] = useState<File>();
  const [sheet, setSheet] = useState<string | null>(null);
  const [inspection, setInspection] = useState<SpreadsheetInspection>();
  const [mode, setMode] = useState<SpreadsheetMappingMode>('SingleAccount');
  const [choices, setChoices] = useState(new Map<string, AccountChoice>());
  const [single, setSingle] = useState(emptyChoice);
  const [preview, setPreview] = useState<ConfirmablePreview>();
  const [pending, setPending] = useState<'inspect' | 'preview' | 'confirm'>();
  const [error, setError] = useState<string>();

  useEffect(() => {
    if (!inspection?.rowCount) return;
    const controller = new AbortController();
    void historyService.getAccounts(controller.signal).then(
      (result) => {
        if (!controller.signal.aborted) setAccounts(result);
      },
      () => {
        if (!controller.signal.aborted) setAccounts('error');
      },
    );
    return () => controller.abort();
  }, [accountsRevision, inspection?.rowCount]);

  function invalidatePreview() {
    setPreview(undefined);
    setError(undefined);
  }

  function chooseFile(selected: File | undefined) {
    setFile(selected);
    setSheet(null);
    setInspection(undefined);
    setMode('SingleAccount');
    setSingle(emptyChoice);
    setChoices(new Map());
    invalidatePreview();
    if (selected) setError(spreadsheetFileSchema.safeParse(selected).error?.issues[0]?.message);
  }

  async function inspect(selectedSheet: string | null = null) {
    const parsed = spreadsheetFileSchema.safeParse(file);
    if (!parsed.success) {
      setError(parsed.error.issues[0]?.message);
      return;
    }
    invalidatePreview();
    setPending('inspect');
    try {
      const result = await importService.inspectSpreadsheet(parsed.data, selectedSheet);
      setInspection(result);
      setSheet(result.sheet);
      setMode(result.hasAccountColumn && result.accountLabels.length > 0 ? 'AccountColumn' : 'SingleAccount');
      setChoices(new Map());
      setSingle(emptyChoice);
    } catch (failure) {
      setError(message(failure, 'Não foi possível ler a planilha.'));
    } finally {
      setPending(undefined);
    }
  }

  function chooseMode(selected: SpreadsheetMappingMode) {
    setMode(selected);
    invalidatePreview();
  }

  function chooseAccount(label: string | undefined, next: AccountChoice) {
    if (label === undefined) setSingle(next);
    else setChoices((values) => new Map(values).set(label, next));
    invalidatePreview();
  }

  async function generatePreview() {
    if (!file || !inspection) return;
    const selectedAccounts =
      mode === 'SingleAccount'
        ? [{ accountId: Number(single.accountId), kind: single.kind }]
        : inspection.accountLabels.flatMap((label) => {
            const choice = choices.get(label);
            return choice?.accountId ? [{ label, accountId: Number(choice.accountId), kind: choice.kind }] : [];
          });
    invalidatePreview();
    const parsed = spreadsheetMappingSchema.safeParse({ mode, accounts: selectedAccounts });
    if (!parsed.success) {
      setError(parsed.error.issues[0]?.message);
      return;
    }

    setPending('preview');
    try {
      const result = await importService.previewSpreadsheet(file, sheet, parsed.data);
      setPreview({ result, mapping: parsed.data });
    } catch (failure) {
      setError(message(failure, 'Não foi possível gerar a prévia.'));
    } finally {
      setPending(undefined);
    }
  }

  async function confirm() {
    if (!file || !preview?.result.previewToken) return;
    setError(undefined);
    setPending('confirm');
    try {
      return await importService.confirmSpreadsheet(file, sheet, preview.mapping, preview.result.previewToken);
    } catch (failure) {
      if (readApiFailure(failure).status === 409) setPreview(undefined);
      setError(message(failure, 'Não foi possível confirmar a importação. Tente novamente.'));
    } finally {
      setPending(undefined);
    }
  }

  return {
    accounts,
    file,
    sheet,
    inspection,
    mode,
    pending,
    error,
    preview: preview?.result,
    retryAccounts: () => {
      setAccounts(undefined);
      setAccountsRevision((revision) => revision + 1);
    },
    choice: (label?: string) => (label === undefined ? single : (choices.get(label) ?? emptyChoice)),
    chooseFile,
    inspect,
    chooseMode,
    chooseAccount,
    generatePreview,
    confirm,
  };
}
