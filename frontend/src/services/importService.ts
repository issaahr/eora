import type {
  BankAccountAlias,
  BankConnectSession,
  BankSyncStatus,
  CardOperationDecision,
  ImportBatchDetail,
  ImportBatchPage,
  ImportMatchPage,
  ImportReviewRequest,
  PersonalBankLink,
  ReviewCardMonthBatchRequest,
  ReviewCardMonthRequest,
  SpreadsheetInspection,
  SpreadsheetMapping,
  SpreadsheetPreview,
} from '../types/imports';
import { api } from './api';

const base = '/api/imports';
const spreadsheet = `${base}/spreadsheet`;

function upload(file: File, sheet: string | null, mapping?: SpreadsheetMapping, previewToken?: string) {
  const form = new FormData();
  form.set('file', file);
  if (sheet) form.set('sheet', sheet);
  if (mapping) form.set('mapping', JSON.stringify(mapping));
  if (previewToken) form.set('previewToken', previewToken);
  return form;
}

export const importService = {
  async getBankSyncStatus(signal: AbortSignal) {
    const { data } = await api.get<BankSyncStatus[]>('/api/pluggy/status', { signal });
    return data;
  },
  async disconnectBank(sourceId: string) {
    await api.post(`/api/pluggy/connections/${sourceId}/disconnect`);
  },
  async startBankConnection(sourceId?: string) {
    const { data } = await api.post<BankConnectSession>('/api/pluggy/connect/attempts', sourceId ? { sourceId } : {});
    return data;
  },
  async linkPersonal(request: PersonalBankLink) {
    await api.post('/api/pluggy/personal', request);
  },
  async completeBankConnection(
    attemptId: string,
    itemId?: string,
    institutionCode?: string,
    mappings?: BankAccountAlias[],
  ) {
    await api.post(`/api/pluggy/connect/attempts/${attemptId}/complete`, { itemId, institutionCode, mappings });
  },
  async getMatches(id: string, number: number, afterId: number) {
    const { data } = await api.get<ImportMatchPage>(`${base}/${id}/items/${number}/matches`, { params: { afterId } });
    return data;
  },
  async runDemo(cycle: 1 | 2) {
    const { data } = await api.post<ImportBatchDetail>(`${base}/demo/${cycle}`);
    return data;
  },
  async inspectSpreadsheet(file: File, sheet: string | null) {
    const { data } = await api.postForm<SpreadsheetInspection>(`${spreadsheet}/inspect`, upload(file, sheet));
    return data;
  },
  async previewSpreadsheet(file: File, sheet: string | null, mapping: SpreadsheetMapping) {
    const { data } = await api.postForm<SpreadsheetPreview>(`${spreadsheet}/preview`, upload(file, sheet, mapping));
    return data;
  },
  async confirmSpreadsheet(file: File, sheet: string | null, mapping: SpreadsheetMapping, previewToken: string) {
    const { data } = await api.postForm<ImportBatchDetail>(
      `${spreadsheet}/confirm`,
      upload(file, sheet, mapping, previewToken),
    );
    return data;
  },
  async list(page: number, signal: AbortSignal) {
    const { data } = await api.get<ImportBatchPage>(base, { params: { page }, signal });
    return data;
  },
  async get(id: string, signal: AbortSignal) {
    const { data } = await api.get<ImportBatchDetail>(`${base}/${id}`, { signal });
    return data;
  },
  async retry(id: string) {
    const { data } = await api.post<ImportBatchDetail>(`${base}/${id}/retry`);
    return data;
  },
  async resolve(id: string, item: number, request: ImportReviewRequest) {
    const { data } = await api.post<ImportBatchDetail>(`${base}/${id}/items/${item}/resolve`, request);
    return data;
  },
  async reviewOperation(id: string, number: number, decision: CardOperationDecision) {
    const { data } = await api.post<ImportBatchDetail>(`${base}/${id}/items/${number}/operation`, { decision });
    return data;
  },
  async resolveSourceChange(id: string, item: number, acceptUpdate: boolean, version: number) {
    const { data } = await api.post<ImportBatchDetail>(`${base}/${id}/items/${item}/source-change`, {
      acceptUpdate,
      version,
    });
    return data;
  },
  async confirmBillingDate(id: string, item: number, billingDueDate: string) {
    const { data } = await api.post<ImportBatchDetail>(`${base}/${id}/items/${item}/billing-date`, { billingDueDate });
    return data;
  },
  async reviewBillingMonth(id: string, item: number, request: ReviewCardMonthRequest) {
    const { data } = await api.post<ImportBatchDetail>(`${base}/${id}/items/${item}/billing-month`, request);
    return data;
  },
  async reviewBillingMonths(id: string, request: ReviewCardMonthBatchRequest) {
    const { data } = await api.post<ImportBatchDetail>(`${base}/${id}/billing-month`, request);
    return data;
  },
};
