# Como uma compra importada chega ao saldo

Uma compra fictícia de **R$ 81,24** foi feita em outubro, com previsão de fatura para novembro. O Livro-caixa precisa responder a duas perguntas independentes. Já existe um lançamento para essa compra? Em que mês o valor entra no total de despesas?

## Da origem ao lote

O conector bancário traduz o movimento do provedor para `IngestionMovementInput`. O importador de planilha usa o mesmo contrato depois que o usuário mapeia as colunas e vincula a conta. O movimento leva a origem, as referências externas da conta e da compra, a direção, o valor e as datas disponíveis. A normalização resolve a conta interna e verifica se há informação suficiente para registrar a operação. O item do lote guarda o resultado, inclusive quando precisa de revisão. [Adaptador Pluggy](../backend/src/Adapters/Pluggy/PluggyMovementMapper.cs) · [Importador de planilhas](../backend/src/Services/SpreadsheetImportService.cs) · [Normalizador](../backend/src/Services/IngestionNormalizer.cs)

## Uma compra, duas leituras

Se o banco enviar a mesma referência da mesma conta com os mesmos dados, o vínculo existente permite reconhecer a compra e preservar o lançamento. Se a compra chegar por outra origem, como uma planilha, a referência pode ser diferente. Nesse caso, o serviço procura lançamentos compatíveis e apresenta as possíveis correspondências. O usuário pode vincular o item ao lançamento existente ou mantê-lo distinto quando forem duas compras legítimas. [Reconciliação do lote](../backend/src/Services/ImportService.cs) · [Consulta de correspondências](../backend/src/Data/Ingestion/EfImportStore.cs)

O teste `ReplayAndProviderReplacementPreserveLedgerIdentityCategoryAndTotals` verifica esse efeito com duas origens fictícias. A segunda traz uma compra de R$ 83,42 já registrada e outra de R$ 12,01. Após confirmar a correspondência, a despesa total é R$ 95,43. Reprocessar os lotes mantém esse valor e a classificação escolhida pelo usuário. [Teste de reprocessamento](../backend/tests/Eora.Api.Tests/ImportReconciliationTests.cs)

## Em que mês entram os R$ 81,24?

| Momento | Resultado no Livro-caixa | Efeito nas despesas |
| --- | --- | --- |
| A origem prevê novembro | A compra aparece como pendente no histórico de novembro. | R$ 0,00 em novembro. |
| O usuário revisa a fatura para dezembro | O mês revisado passa a orientar o consolidado. A data da compra continua em outubro. | R$ 81,24 em dezembro. |
| A origem informa vencimento em novembro | A divergência fica disponível para revisão. | Os R$ 81,24 continuam em dezembro enquanto a decisão está pendente. |
| O usuário aceita a atualização | O vencimento confirmado passa a determinar o mês dessa compra. | R$ 81,24 em novembro e R$ 0,00 em dezembro. |

Esses valores são conferidos pela API no teste `ReviewsBillingMonthFromHistoryAndImportsAndKeepsTheDecisionWhenTheProviderDisagrees`. Para reproduzir os cenários, prepare um PostgreSQL descartável e execute a suíte de reconciliação. [Teste de revisão de fatura](../backend/tests/Eora.Api.Tests/ImportReconciliationTests.BillingMonths.cs) · [Regras de revisão](../backend/src/Services/ImportService.BillingMonth.cs) · [Comandos de verificação](../backend/README.md#verificar-reconciliação-no-postgresql)
