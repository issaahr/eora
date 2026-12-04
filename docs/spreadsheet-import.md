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
| `operacao` | Opcional. Use `pagamento_fatura` para o débito da conta pagadora ou o crédito no cartão. Deixe `vencimento_fatura` vazio nessas linhas. O pagamento segue para revisão e fica fora das despesas. |

Exclua transferências entre contas próprias do arquivo de importação. Para pagamentos de fatura, preencha `operacao` antes de importar o extrato. Por exemplo, `10/11/2026;50,25;Pagamento fictício;debito;Conta corrente;;pagamento_fatura` indica a saída na conta pagadora.

Para datas numéricas no XLSX, o Eora reconhece os formatos internos padronizados de data (IDs 14 a 17 e 22) e formatos personalizados cuja seção aplicável indique uma data. Se o Excel usar um formato interno localizado ou ambíguo, aplique um formato de data explícito ou digite `DD/MM/AAAA` como texto.

O limite é de 100 linhas de movimentação, 60 KiB por arquivo e 250 caracteres por célula. A prévia pede que o arquivo seja dividido quando o conjunto de células excede o limite de conteúdo. Linhas vazias são ignoradas. Se um campo importado no Excel contém fórmula, cole o resultado como valor antes de enviar. Use o formato de data nas células de data e vencimento do Excel ou insira o texto `DD/MM/AAAA`. Valores com casas decimais significativas além da escala do Livro-caixa recebem erro. A confirmação informa quantas linhas válidas serão enviadas. Um CSV com aspas abertas que impeçam identificar o restante dos registros exige correção do arquivo antes de confirmar.

As amostras fictícias incluem uma receita, uma despesa com centavos e duas compras no cartão. A compra com vencimento em 10/11/2026 entra em novembro. A outra fica em revisão. [Modelo CSV](../frontend/public/modelo-importacao.csv) · [Modelo Excel](../frontend/public/modelo-importacao.xlsx)

Editar descrição, data ou valor de um lançamento pelo Livro-caixa preserva o vínculo com o lote original. Um arquivo modificado gera uma nova importação. Confira as possíveis duplicatas e escolha entre vincular ao lançamento existente e manter os dois. Se as informações diferirem o suficiente, a linha pode entrar como uma compra nova.

Reenviar o mesmo arquivo com a mesma aba e os mesmos destinos efetivos no mesmo espaço reutiliza o lote. O servidor reconhece lotes legados quando consegue reconstruir sua chave com os destinos do arquivo reenviado, inclusive entre os modos de conta única e coluna de conta. Se as linhas que ainda podem ser aplicadas divergem da prévia, o resultado indica um conflito antes de gravar lançamentos. A conta de destino deve manter a classificação que já foi confirmada pelos vínculos de ingestão. Possíveis correspondências com outra origem aparecem no resultado para revisão. Para uma compra que ficou pendente, use **Confirmar vencimento** no próprio lote quando a data estiver confirmada. Consulte o [contrato de ingestão](ingestion-contract.md) para as regras de conciliação.

## Conferir o fluxo com dados fictícios

1. Cadastre uma conta corrente e um cartão no Livro-caixa. Abra **Importar planilha**, envie um dos modelos e vincule os dois valores da coluna `conta`. Classifique o cartão como **Cartão de crédito** no vínculo.
2. Gere a prévia. Confira R$ 83,42 e o aviso da compra sem vencimento. Para exercitar a validação, acrescente uma linha fictícia com uma data como `31/11/2026` e confirme que a linha incorreta fica de fora.
3. Confirme e reenvie o mesmo arquivo com os mesmos vínculos. Confira que o resultado abre o mesmo lote. Importe o outro formato no mesmo espaço e abra as possíveis correspondências no resultado.
4. Consulte outubro e novembro no Livro-caixa. Outubro inclui a despesa de R$ 83,42 e novembro inclui a cobrança de R$ 50,25. A cobrança sem vencimento continua em revisão.

O teste `SpreadsheetPreviewAndConfirmationUseTheSameLedgerAndKeepBatchesIsolated` exercita as rotas HTTP com PostgreSQL, incluindo duas confirmações concorrentes e a tentativa de consultar o lote de outro espaço. Use a [configuração de verificação relacional](../backend/README.md#verificar-reconciliação-no-postgresql).
