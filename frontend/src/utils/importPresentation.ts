export function importDateLabel(value: string) {
  return value === '0001-01-01' ? 'Data indisponível' : value.split('-').reverse().join('/');
}

export function importLabel(labels: Readonly<Partial<Record<string, string>>>, code: string, fallback: string) {
  // Códigos recebidos não devem acessar propriedades herdadas dos mapas de apresentação.
  return Object.prototype.hasOwnProperty.call(labels, code) ? (labels[code] ?? fallback) : fallback;
}
