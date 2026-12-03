import { TextField } from '@mui/material';

export function BankReferenceMappingField({
  value,
  valid,
  onChange,
}: {
  value: string;
  valid: boolean;
  onChange: (value: string) => void;
}) {
  return (
    <details>
      <summary>Conferir IDs que mudaram na origem</summary>
      <TextField
        fullWidth
        multiline
        label="Correspondências confirmadas em JSON"
        value={value}
        helperText={
          valid
            ? 'Informe currentAccount e originalAccount. Para IDs trocados, use movements. Para uma mudança de janela, liste os IDs antigos em window.outsideWindow e os novos em window.newMovements.'
            : 'Confira o JSON e os UUIDs informados.'
        }
        error={!valid}
        onChange={(event) => onChange(event.target.value)}
      />
    </details>
  );
}
