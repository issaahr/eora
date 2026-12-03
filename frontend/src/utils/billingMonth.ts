import type { BillingForecastEvidence } from '../types/imports';

export const forecastEvidenceLabels: Record<BillingForecastEvidence, string> = {
  ProviderForecast: 'Previsão informada pela origem.',
  StatementPostingDate: 'Data de lançamento na fatura entre fechamentos conhecidos.',
  MovementDate: 'Data da movimentação dentro de um ciclo de fatura conhecido.',
};
