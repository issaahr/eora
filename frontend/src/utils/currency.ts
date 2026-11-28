/**
 * Formata valores monetários no padrão brasileiro.
 */
const brlFormatter = new Intl.NumberFormat('pt-BR', {
  style: 'currency',
  currency: 'BRL',
});

export function formatCurrency(value: number): string {
  return brlFormatter.format(value);
}

/**
 * Formata um decimal canônico da API sem perder centavos em valores grandes.
 */
export function formatDecimalCurrency(value: string): string {
  const [whole, fraction] = value.split('.');
  return brlFormatter
    .formatToParts(whole === '-0' ? -0 : BigInt(whole))
    .map((part) => (part.type === 'fraction' ? fraction : part.value))
    .join('');
}
