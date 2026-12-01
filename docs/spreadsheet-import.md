# Importação de planilhas

Prepare um arquivo `.xlsx` ou `.csv` com os cabeçalhos abaixo na primeira linha preenchida. Cada linha seguinte representa um movimento em BRL. A ordem das colunas é livre. O CSV usa UTF-8 e ponto e vírgula como separador. No Excel, use uma aba visível com os movimentos e escolha a aba em Importar quando houver mais de uma.

| Coluna | Preenchimento |
| --- | --- |
| `data` | Data da movimentação ou compra, em `DD/MM/AAAA` ou como data sem horário no Excel. |
| `valor` | Valor positivo, sem símbolo de moeda ou separador de milhar. Use vírgula decimal no CSV, por exemplo `83,42`. No Excel, prefira uma célula numérica. |
| `descricao` | Texto com a descrição do movimento. No CSV, use aspas se o texto contiver o separador. |
| `tipo` | `debito` para uma saída ou `credito` para uma entrada, da perspectiva da conta. |
| `conta` | Opcional. Use um nome por conta de origem e associe cada nome a uma conta do Eora na prévia. Para um arquivo de conta única, escolha a conta de destino na interface. |
| `vencimento_fatura` | Opcional. Para débito de cartão, use a data confirmada da fatura que contém a cobrança. Com o campo vazio, a cobrança segue para revisão e fica fora do consolidado. |

O limite é de 100 linhas de movimentação e 60 KiB por arquivo. Linhas vazias são ignoradas. Se um campo importado no Excel contém fórmula, cole o resultado como valor antes de enviar. Uma data inválida ou um valor fora da precisão do Livro-caixa aparece na prévia com o motivo. A confirmação informa quantas linhas válidas serão enviadas.

As amostras fictícias incluem uma receita, uma despesa com centavos e duas compras no cartão. A compra com vencimento em 10/11/2026 entra em novembro. A outra fica em revisão. [Modelo CSV](../frontend/public/modelo-importacao.csv) · [Modelo Excel](../frontend/public/modelo-importacao.xlsx)

Reenviar o mesmo arquivo com a mesma aba e o mesmo mapeamento no mesmo espaço reutiliza o lote. Possíveis correspondências com outra origem aparecem no resultado para revisão. Consulte o [contrato de ingestão](ingestion-contract.md) para as regras de conciliação.
