# Contrato interno de ingestão

A HEM-12 define como um adaptador bancário ou de planilha entrega movimentos ao Eora. O adaptador traduz os dados da fonte. O Eora valida os movimentos e entrega os registros normalizados à reconciliação. A gravação usa as regras financeiras do Livro-caixa. Os exemplos descrevem o formato interno a implementar. [HEM-12](https://github.com/issaahr/eora/issues/12) · [HEM-14](https://github.com/issaahr/eora/issues/14)

## Origem e vínculo com a conta

| Campo | Obrigatório | Significado |
| --- | --- | --- |
| `sourceRef` | Sim | UUID interno da conexão bancária ou do lote de planilha. O servidor gera o identificador e estabelece esse contexto após autorizar a origem. |
| `externalAccountRef` | Sim | Referência da conta na origem. Em planilhas, o importador gera a referência a partir do vínculo com a conta selecionada ou mapeada. |
| `externalMovementRef` | Sim | Identificador opaco do movimento dentro da conta na origem. Em planilhas, identifica a linha dentro do lote. |

O servidor resolve o espaço pessoal e a conta interna pelo vínculo da origem autorizada com a conta externa. Uma conta da origem ainda sem vínculo segue para revisão. Um vínculo com outro espaço é rejeitado. O mesmo espaço pode ter várias origens ligadas à mesma conta interna.

`IIngestionReferenceStore` é a porta que a aplicação usa para criar origens, vincular contas, resolver a conta interna e registrar referências de movimento. A implementação EF Core fica na persistência. Chaves estrangeiras compostas exigem que a origem e a conta do vínculo pertençam ao mesmo espaço e que a referência de movimento aponte para um vínculo desse espaço. As referências externas são opacas e preservam maiúsculas e minúsculas. O limite de tamanho fica em `IngestionReferenceRules.MaxExternalReferenceLength`.

A chave de rastreio combina espaço, origem, conta externa e referência do movimento. Repetir essa chave indica o mesmo registro da origem, inclusive quando ele chega com informações atualizadas. A reimportação da mesma planilha para a mesma conta deve reutilizar a identidade do lote, conforme o fluxo da HEM-15. Quando outro provedor traz um ID diferente para o mesmo movimento, a HEM-14 encaminha a possível correspondência para revisão. Confirmar a correspondência preserva o ID interno, as categorias corrigidas e os vínculos existentes. [HEM-14](https://github.com/issaahr/eora/issues/14) · [HEM-15](https://github.com/issaahr/eora/issues/15)

Na sincronização Pluggy, o reenvio do mesmo conjunto de movimentos durante uma tentativa retomada
reaproveita o lote. Uma leitura posterior a uma sincronização concluída pode registrar um novo
lote para os mesmos dados. Isso permite revisar uma transação cujo valor ou vencimento voltou a
um estado anterior, preservando a identidade interna do lançamento.
A leitura completa percorre o histórico disponibilizado pela Pluggy. Entre leituras completas,
a leitura incremental usa o marcador de criação no provedor com sobreposição.

Para uma referência vinculada, somente a observação válida processada de maior ordem pode
oferecer uma decisão de alteração financeira. Uma revisão superada continua disponível para
consulta com o motivo `SourceChangeSuperseded`. A tentativa de resolvê-la retorna `409`, inclusive
se a versão do Livro-caixa estiver atualizada.

Ao criar o vínculo, a origem autorizada informa o tipo interno `BankAccount` ou `CreditCard`. A aplicação resolve a conta e o seu tipo pelo vínculo persistido. Repetir o vínculo com a mesma conta e tipo é aceito. Substituir a conta ou um tipo já confirmado retorna conflito. Vínculos anteriores à classificação ficam `Unclassified` e exigem confirmação do tipo para consolidar movimentos. Registrar uma referência de movimento reserva a identidade na origem. A HEM-14 associa essa referência ao lançamento interno após a reconciliação.

## Dados do movimento

| Campo | Obrigatório | Regra |
| --- | --- | --- |
| `movementDate` | Sim | Data civil da movimentação informada pela fonte, em `AAAA-MM-DD`. O adaptador preserva datas civis e converte instantes com fuso para `America/Fortaleza` quando o campo representa um instante real. |
| `description` | Sim | Descrição preenchida após remover espaços nas pontas. Usa o limite de tamanho dos lançamentos do Livro-caixa. |
| `direction` | Sim | `Debit` ou `Credit`, da perspectiva da conta. |
| `amount` | Sim | Valor positivo em `decimal`, com a precisão e a escala do Livro-caixa. No JSON ilustrativo, usa texto decimal com ponto. |
| `currency` | Sim | Moeda do valor normalizado. O MVP consolida em `BRL`. Se a fonte informar uma compra em outra moeda e o valor correspondente na conta em reais, use o valor em reais. Sem esse valor, encaminhe para revisão. |
| `settlementStatus` | — | `Pending` ou `Settled`, quando a fonte informar a situação da movimentação. É independente da confirmação do vencimento da fatura. |
| `suggestedCategory` | — | Texto sugerido pela origem, com o limite de tamanho do catálogo após remover espaços nas pontas. Texto vazio equivale a ausência de sugestão. Valores acima do limite ou com caractere NUL tornam o item `Invalid` com o código `InvalidSuggestedCategory`. A sugestão respeita a decisão manual, inclusive quando o usuário deixa a transação sem categoria. |
| `operationHint` | — | Indício traduzido pelo adaptador. `CardCharge` indica cobrança, `CardBillPayment` indica possível pagamento de fatura e `CardAdjustment` indica um ajuste no cartão, como cashback ou estorno. A direção por si só não define receita, despesa ou transferência. |
| `card` | Para `CardCharge` | Metadados da compra, da parcela e da fatura. |

Na criação de uma despesa, a ingestão procura a sugestão pelo nome normalizado no catálogo do espaço. Sem correspondência, usa a mesma descrição após aparar espaços nas pontas e ignorar diferenças entre maiúsculas e minúsculas. A categoria só é sugerida se todas as decisões manuais anteriores para a descrição no espaço apontarem para a mesma categoria. Um histórico vazio, decisões divergentes ou uma escolha explícita de deixar sem categoria impedem essa sugestão por descrição.

Na implementação, use **enums para os conjuntos fechados** de direção, situação, indício de operação, estado de fatura e resultado da validação. Use **constantes nomeadas e centralizadas** para valores fixos da regra de negócio, como moeda, fuso, precisão, escala e limites de campos. Reaproveite as definições do Livro-caixa. O adaptador converte os valores da fonte para essas definições antes de entregá-los ao contrato.

## Cobranças de cartão e mês do consolidado

Um débito identificado como cobrança em uma conta de cartão usa `CardCharge` e traz `card` mesmo quando o vencimento ainda é desconhecido. Se o vínculo for de cartão e os metadados estiverem ausentes, o movimento segue para revisão sem mês consolidado, inclusive quando o adaptador omitir `CardCharge`. Cobranças de cartão recebidas em um vínculo bancário também seguem para revisão. Em `card`, preserve `purchaseDate` em `AAAA-MM-DD` quando a origem informar a data original. `installmentNumber` e `totalInstallments` são opcionais. Valide a faixa quando os dois estiverem presentes. Cada parcela recebida tem sua referência de movimento e seu próprio valor. Cada parcela confirmada entra apenas no mês da fatura correspondente.

| `card.billingStatus` | Campos de data | Efeito |
| --- | --- | --- |
| `Confirmed` | `billingDueDate` obrigatório em `AAAA-MM-DD`. Quando a data original da compra estiver disponível, o vencimento deve ser no mesmo dia ou posterior. A previsão é descartada. | A cobrança entra no Livro-caixa consolidado, no Resumo e no limite da categoria no mês do vencimento. |
| `Forecast` | `forecastBillingMonth` obrigatório em `AAAA-MM`. O vencimento permanece ausente. | A cobrança pode aparecer como provisória no mês previsto. Fica fora dos totais consolidados e do consumo do limite. |
| `Unknown` | Vencimento e mês previsto ausentes. | A cobrança fica para revisão, sem entrar no consolidado. |

**Compras à vista e parcelas entram no consolidado com a fatura vinculada ou com um mês confirmado pelo usuário.** Uma previsão, a data da compra, a data de lançamento na fatura e o vencimento da fatura atual do cartão não confirmam, por si sós, o mês daquela cobrança. Quando a mesma referência chega com o vencimento confirmado, a reconciliação atualiza a cobrança existente. Fora do cartão, o mês de referência segue a data da movimentação. [Escopo do MVP](project-scope.md)

O mês revisado é guardado separadamente do vencimento da fatura. Ele tem prioridade no Histórico, no Resumo e nos limites. A compra provisória aparece no mês estimado do Histórico sem compor seus totais. Se a origem confirmar um mês diferente do escolhido, a divergência aparece na revisão de alterações da origem e a decisão anterior permanece até a conciliação. Em Importar, compras com a mesma previsão podem ser confirmadas juntas. A revisão de possível duplicata também se aplica ao registrar uma compra sem mês pela primeira vez.

O registro de decisões guarda mês anterior, sugerido e escolhido, tipo de decisão, instante, referência interna do lançamento e lote/item quando a revisão ocorre em Importar. Previsões que carregam evidência e versão da regra preservam esses campos para avaliação futura. As projeções persistidas antes da entrega podem ser exibidas no Histórico depois de reprocessar o lote que contém a compra.

A previsão explícita da origem ou a data de lançamento na fatura dentro de um único ciclo sustentam uma sugestão de alta confiança. Usar a data genérica da movimentação dentro de um ciclo, longe dos cortes, tem confiança menor. Ambas seguem provisórias até a confirmação. Um conflito ou a falta de ciclo identificável deixa o mês para revisão.

Ao confirmar que uma cobrança importada corresponde a um lançamento que ainda não tem vencimento, o Eora aplica o vencimento confirmado ao registro existente. O lançamento conserva o ID, a categoria e a data original da compra. O consolidado passa a usar o mês da fatura.

O adaptador interpreta a operação explícita em conjunto com o tipo de conta. No cartão, `PAGAMENTO` indica compra e `PAGAMENTO_FATURA` indica pagamento da fatura. Cashback e estorno conservam suas naturezas na revisão. O titular pode confirmar cashback como receita ou registrar estorno, ajuste ou pagamento fora das despesas. No Sandbox básico, um crédito negativo sem operação explícita exige outra evidência para identificar uma compra, como número e total válidos de parcelas. A pessoa pode resolver a natureza restante em Importar.

O adaptador preserva `purchaseDate` quando disponível e usa o `dueDate` da fatura do mesmo
cartão vinculada pelo `billId`. Sem vínculo resolvido, traduz `billForecastDate` para um mês
provisório. Também pode estimar o mês com a data de lançamento na fatura e os fechamentos
de dois meses consecutivos. Com apenas a data genérica da movimentação, a estimativa exige
pelo menos três dias de margem em relação aos dois fechamentos e exclui movimentos com
indicação de parcelamento ou referência de fatura sem vínculo. Uma divergência entre campos de previsão ou entre a
previsão da origem e o ciclo inferido pela data de lançamento na fatura segue para revisão.
Credenciais, paginação, webhooks e campos do Pluggy ficam no adaptador da HEM-13.
[Transações do Pluggy](https://docs.pluggy.ai/en/reference/transaction/transactions-retrieve) · [Faturas do Pluggy](https://docs.pluggy.ai/en/reference/bill/bills-retrieve) · [HEM-11](https://github.com/issaahr/eora/issues/11) · [HEM-13](https://github.com/issaahr/eora/issues/13)

Se o pagamento da fatura for identificado, a reconciliação verifica a cobertura das cobranças e o vínculo com a conta pagadora antes de tratá-lo como transferência própria. Se só chegar o pagamento, sinalize cobertura incompleta e encaminhe para revisão. O pagamento fica fora das despesas e não consome o limite. [Escopo do MVP](project-scope.md)

Em um crédito de cartão com `operationHint: CardBillPayment`, o adaptador pode enviar `billPayment` com `payerExternalAccountRef` (conta pagadora da mesma origem), `billingDueDate` (vencimento confirmado) e `chargeReferences` (referências únicas das cobranças cobertas da conta do cartão). A reconciliação confere o vínculo da conta pagadora e exige que todas as referências correspondam a cobranças confirmadas desse cartão para o vencimento e que a soma corresponda ao pagamento. Com cobertura incompleta, o item fica em revisão e pode ser reprocessado quando as cobranças chegarem.

Quando a origem fornece as duas pontas, use `billPayment.payerDebit` no crédito para informar `externalMovementRef` e `movementDate` do débito. Um débito reconhecido pelo adaptador usa `operationHint: CardBillPayment` e aguarda a confirmação pelo crédito. O Eora usa a data do débito para a transferência e associa as duas referências ao mesmo lançamento. Se o débito já entrou como despesa com os mesmos dados financeiros, a reconciliação atualiza esse lançamento para transferência preservando seu ID. Divergências mantêm o item em revisão.

## Resultado da validação e encaminhamento

A porta `IIngestionNormalizer` recebe um `IngestionMovementInput` por vez, já traduzido pelo adaptador. As datas civis entram como `DateOnly`. O mês previsto usa o primeiro dia do mês como representação interna. O validador usa os mesmos limites de descrição, precisão e escala dos lançamentos manuais. Valores com casas decimais significativas além da escala são rejeitados antes da normalização.

- `Ready` encaminha o item validado à reconciliação. Uma previsão de fatura válida segue com estado provisório.
- `NeedsReview` mantém a referência e um motivo de revisão, como conta sem vínculo, valor em reais indisponível, cobrança sem mês conhecido ou pagamento sem correspondência.
- `Invalid` rejeita entradas fora do contrato, como campo obrigatório ausente, valor zero, valor negativo ou precisão incompatível. Informa o motivo por item.

O resultado traz códigos de motivo por campo. Uma origem inexistente ou de outro espaço retorna o mesmo código, `SourceUnavailable`. Para uma origem autorizada sem conta vinculada, o candidato segue para revisão com o identificador de conta vazio.

O candidato entregue à HEM-14 contém o movimento normalizado, a conta interna quando resolvida, o mês apto ao consolidado e o estado da referência. `Unbound` indica conta sem vínculo, `New` indica referência recém-registrada e `Existing` indica referência já existente. Uma referência existente ainda entrega o candidato, pois ele pode trazer uma confirmação de fatura ou outra atualização. O mês do consolidado fica vazio para previsões e itens em revisão. A gravação no Livro-caixa e a resolução de duplicatas pertencem à HEM-14.

## Exemplos fictícios

Os registros abaixo representam duas entradas comuns, uma compra à vista cobrada no mês seguinte, a chegada e a confirmação de uma parcela e um possível pagamento. As referências são fictícias. Os dois registros com referência `parcela-2` representam recebimentos sucessivos do mesmo movimento.

```json
[
  {
    "sourceRef": "061d03a4-ad78-4cd2-aadd-919964babd0c",
    "externalAccountRef": "conta-corrente-exemplo",
    "externalMovementRef": "debito-1",
    "movementDate": "2026-10-05",
    "description": "Mercado fictício",
    "direction": "Debit",
    "amount": "83.42",
    "currency": "BRL",
    "suggestedCategory": "Alimentação"
  },
  {
    "sourceRef": "27ca5129-54b8-4f7c-a246-81bcf9196b22",
    "externalAccountRef": "conta-mapeada-exemplo",
    "externalMovementRef": "linha-7",
    "movementDate": "2026-10-06",
    "description": "Recebimento fictício",
    "direction": "Credit",
    "amount": "1800.00",
    "currency": "BRL"
  },
  {
    "sourceRef": "061d03a4-ad78-4cd2-aadd-919964babd0c",
    "externalAccountRef": "cartao-exemplo",
    "externalMovementRef": "compra-a-vista",
    "movementDate": "2026-10-29",
    "description": "Compra à vista fictícia",
    "direction": "Debit",
    "amount": "50.25",
    "currency": "BRL",
    "operationHint": "CardCharge",
    "card": {
      "purchaseDate": "2026-10-29",
      "billingStatus": "Confirmed",
      "billingDueDate": "2026-11-10"
    }
  },
  {
    "sourceRef": "061d03a4-ad78-4cd2-aadd-919964babd0c",
    "externalAccountRef": "cartao-exemplo",
    "externalMovementRef": "parcela-2",
    "movementDate": "2026-10-29",
    "description": "Compra parcelada fictícia",
    "direction": "Debit",
    "amount": "300.00",
    "currency": "BRL",
    "settlementStatus": "Pending",
    "operationHint": "CardCharge",
    "card": {
      "purchaseDate": "2026-10-29",
      "installmentNumber": 2,
      "totalInstallments": 3,
      "billingStatus": "Forecast",
      "forecastBillingMonth": "2026-12"
    }
  },
  {
    "sourceRef": "061d03a4-ad78-4cd2-aadd-919964babd0c",
    "externalAccountRef": "cartao-exemplo",
    "externalMovementRef": "parcela-2",
    "movementDate": "2026-10-29",
    "description": "Compra parcelada fictícia",
    "direction": "Debit",
    "amount": "300.00",
    "currency": "BRL",
    "settlementStatus": "Settled",
    "operationHint": "CardCharge",
    "card": {
      "purchaseDate": "2026-10-29",
      "installmentNumber": 2,
      "totalInstallments": 3,
      "billingStatus": "Confirmed",
      "billingDueDate": "2026-12-10"
    }
  },
  {
    "sourceRef": "061d03a4-ad78-4cd2-aadd-919964babd0c",
    "externalAccountRef": "cartao-exemplo",
    "externalMovementRef": "pagamento-fatura",
    "movementDate": "2026-11-10",
    "description": "Pagamento de fatura fictício",
    "direction": "Credit",
    "amount": "50.25",
    "currency": "BRL",
    "operationHint": "CardBillPayment"
  }
]
```

## Resultados esperados

- Em **outubro**, o débito bancário soma R$ 83,42 em despesas e a linha da planilha soma R$ 1.800,00 em receitas.
- Em **novembro**, a compra à vista soma R$ 50,25 em despesas e, quando categorizada, consome o limite. O crédito do pagamento segue para a reconciliação como possível transferência própria.
- Em **dezembro**, a parcela prevista fica fora do consolidado. A confirmação da mesma referência acrescenta R$ 300,00 uma vez. Sem previsão e sem vencimento, o estado seria `Unknown` e a parcela continuaria fora do total.
- Na **troca de provedor**, um segundo adaptador fictício envia o débito de outubro com outra referência externa vinculada à mesma conta interna. A HEM-12 normaliza os dois registros pelo mesmo contrato. A HEM-14 verifica a correspondência e mantém o lançamento interno quando ela for confirmada.

## Verificação no PostgreSQL

Crie um banco descartável vazio para a execução e configure `ConnectionStrings__DefaultConnection` no ambiente de execução. Aplique as migrations e rode os testes com a mesma conexão. O worker seleciona a próxima conexão agendada entre todos os espaços do perfil. Ao reutilizar uma base de testes, uma conexão fictícia de uma execução anterior pode voltar à fila antes da conexão do cenário atual.

```powershell
dotnet ef database update --project backend/src
$env:EORA_TEST_INGESTION_POSTGRES = $env:ConnectionStrings__DefaultConnection
dotnet test backend/tests/Eora.Api.Tests/Eora.Api.Tests.csproj --filter "FullyQualifiedName~IngestionReferenceStoreTests|FullyQualifiedName~IngestionAdapterContractTests"
Remove-Item Env:EORA_TEST_INGESTION_POSTGRES
```

O teste de contrato cadastra uma conta com um lançamento manual fictício e normaliza três versões da mesma despesa de R$ 83,42. O primeiro provedor envia valor decimal com sinal, o segundo envia centavos como inteiro e a planilha de teste usa CSV com data e valor no formato brasileiro. Cada adaptador traduz a entrada para `IngestionMovementInput` e usa a mesma porta `IIngestionNormalizer`. Os três candidatos retornam a mesma conta interna e preservam referências externas distintas.

Ao repetir os movimentos em um novo contexto, a aplicação reconhece cada referência como existente e ainda entrega os candidatos à reconciliação. O Livro-caixa contém o lançamento manual original. A correspondência entre os três candidatos e o lançamento é responsabilidade da HEM-14. O leitor CSV do teste exercita o contrato interno. A HEM-15 oferece upload, prévia e validação por linha na área Importar. [Formato e modelos de planilha](spreadsheet-import.md)

Os demais testes conferem o isolamento entre espaços, valores inválidos, itens em revisão e a transição de uma parcela prevista para confirmada com a mesma referência. Com PostgreSQL, verificam também vínculos e registros de movimento concorrentes.

O teste `CardBatchDetailReadsReferencesAndTransactionsInBulk` mede apenas a leitura do detalhe de um lote já processado. Para 1, 20 e 100 compras de cartão com previsão, o detalhe usa duas consultas ao PostgreSQL. A primeira lê o lote e seus itens. A segunda reúne as referências e os lançamentos visíveis. Revisões de duplicata e mudanças da origem podem precisar de consultas adicionais.

## Natureza do cartão e releitura

A operação explícita do cartão precede a direção e o sinal. `PAGAMENTO` representa a operação de compra e `PAGAMENTO_FATURA` identifica liquidação de fatura. Cashback, estorno, tarifa e operação desconhecida seguem caminhos distintos no adaptador. Na ausência de operação, a categoria de pagamento da fatura só ajuda quando a direção e a conta são compatíveis. Um crédito negativo com descrição abreviada pode exigir identificação manual. [Contrato de transações da Pluggy](https://docs.pluggy.ai/en/reference/transaction/transactions-retrieve)

A fatura recuperada pelo ID oferece evidência direta de vencimento. Uma previsão do provedor ou um intervalo entre fechamentos históricos pode sugerir um mês provisório. Fechamento isolado, conflito entre evidências e proximidade ambígua do fechamento aguardam a pessoa. A data de postagem oferece evidência mais específica que a data genérica. Compras sem mês ficam em Importar. O Histórico exclui as provisórias do consolidado até a confirmação. A decisão guarda fundamento, versão da regra, mês sugerido e mês selecionado quando disponíveis. [Ciclo da fatura](https://docs.pluggy.ai/en/docs/products/credit-card-bills)

A API devolve as ações elegíveis em `operationChoices`. A decisão manual fica na referência da origem. O reprocessamento manual remapeia os itens de cartão do lote pela conta e pelo ID do movimento, dentro do perfil verificado. Um pagamento sem cobertura pode ser registrado como revisado fora do Livro-caixa, sem criar uma segunda despesa. [Exemplo HTTP](../backend/README.md#vínculo-pessoal-e-releitura)
