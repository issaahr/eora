# Backend

API REST desenvolvida em ASP.NET Core 10 utilizando Entity Framework Core e PostgreSQL.

<p align="center">
  <img src="https://img.shields.io/badge/.NET%2010-512BD4?logo=dotnet&logoColor=white" />
  <img src="https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white" />
  <img src="https://img.shields.io/badge/Entity%20Framework%20Core-512BD4?logo=dotnet&logoColor=white" />
  <img src="https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white" />
  <img src="https://img.shields.io/badge/xUnit-5C2D91?logo=.net&logoColor=white" />
</p>

## Estrutura

```text
backend
├── src
│   ├── Controllers
│   ├── Data
│   ├── DTOs
│   ├── Entities
│   ├── Enums
│   ├── Exceptions
│   ├── Middlewares
│   ├── Migrations
│   ├── Rules
│   ├── Services
│   └── Validators
└── tests
```

## Organização

O projeto segue uma arquitetura em camadas.

- Controllers recebem as requisições HTTP.
- Services concentram as regras de negócio.
- Validators validam os DTOs de entrada.
- Data contém o contexto do Entity Framework e os mapeamentos.
- DTOs representam contratos de entrada e saída.
- Rules encapsulam regras reutilizáveis que não dependem de infraestrutura.
- Exceptions definem exceções específicas da aplicação.

## Executando sem Docker

### Configurar User Secrets

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=expense-manager;Username=expense-manager;Password=<senha>"
```

### Subir apenas o banco

```bash
docker compose up postgres -d
```

### Executar a API

```bash
dotnet run
```

## Configuração de rede

Para exposição em rede, termine HTTPS no proxy reverso e mantenha a API e o PostgreSQL em rede privada. Injete `ConnectionStrings__DefaultConnection` no servidor pelo gerenciador de segredos do ambiente e configure `AllowedHosts` com os hosts da API. Configure os IPs de proxies confiáveis em `Security__TrustedProxies__0`, `Security__TrustedProxies__1` e assim por diante. O proxy deve substituir `X-Forwarded-For` e `X-Forwarded-Proto` ao encaminhar a requisição. A API considera apenas o proxy imediato configurado. Fora de desenvolvimento a API redireciona HTTP para HTTPS.

Para frontend e API em origens diferentes, configure `Security__AllowedOrigins__0`, `Security__AllowedOrigins__1` e assim por diante com as origens completas, incluindo porta quando aplicável e sem barra final. Use origens HTTPS em produção. O desenvolvimento aceita `http://localhost:5173` e `http://127.0.0.1:5173` por padrão. O Compose define listas próprias em `Security__Development__AllowedOrigins__0`, `__1` e `Security__Production__AllowedOrigins__0`. A lista do ambiente ativo tem precedência sobre toda a lista compartilhada, inclusive quando o arquivo local da API contém índices antigos. O Swagger está disponível em desenvolvimento.

## Publicação e Pluggy Sandbox

Na demonstração pública, use um banco separado e um espaço fictício por visitante.
Gere as imagens com `docker build -t eora-api ./backend` e
`docker build --target production -t eora-web ./frontend`. Aplique as migrations antes de
liberar tráfego. Configure a API em `Production` com `BankConnections__Profile=Demo`,
`Swagger__Enabled=true`, `AllowedHosts` para o domínio publicado, o proxy imediato em
`Security__TrustedProxies__0` e um volume persistente em `Security__DataProtectionKeyPath`.
Forneça a conexão do banco pelo gerenciador de segredos. Na borda HTTPS, encaminhe `/api`,
`/swagger` e `/health` à API e as demais rotas ao frontend na mesma origem. O proxy fornece
`X-Forwarded-For` e `X-Forwarded-Proto`.

O fluxo básico do Sandbox pode ser testado localmente pela interface, mantendo as portas em
loopback. O guia cobre a configuração do widget, a reconexão e a conferência dos lotes.
[Guia do Pluggy Sandbox](../docs/pluggy-sandbox.md)

Veja os valores anteriores e atuais, a identificação de origens antigas e a publicação em [Perfis de conexão](../docs/bank-connections.md).

### API de conexões bancárias

Para reproduzir uma configuração incompleta em uma instalação de teste, selecione
`BankConnections__Profile=Pluggy` e deixe `Pluggy__ClientId` vazio.
Reinicie a API, consulte `/health` e entre com um usuário
fictício. O login e `GET /api/session` retornam `bankConfigurationUnavailable: true`.
Em **Importar**, o aviso de indisponibilidade acompanha as operações de planilha.
O Livro-caixa continua aceitando lançamentos manuais. O operador encontra o diagnóstico
no log de inicialização e reinicia a API depois de corrigir a configuração.
Um perfil explicitamente desabilitado devolve o indicador como `false`.

No perfil regular, a resposta de criação de tentativa com `"connectorIds":[]`
indica que o widget deve usar o catálogo configurado no Dashboard. Uma lista
preenchida restringe a seleção. O servidor verifica o canal do item na Pluggy
antes de vinculá-lo ao espaço autenticado.

Com o Sandbox habilitado, autentique um usuário fictício conforme [Acesso individual](#acesso-individual).
Use sua sessão, o cabeçalho `X-CSRF-Token` e `Content-Type: application/json` nos dois POSTs.

1. Envie `{}` em `POST /api/pluggy/connect/attempts` e abra o widget com o `token` devolvido.
2. Ao autorizar o banco no widget, envie `{"itemId":"9ba4634a-2374-4968-bb27-97cecda0d5d1"}` a
   `POST /api/pluggy/connect/attempts/{attemptId}/complete`. Substitua o UUID de exemplo pelo item
   retornado pelo widget e use o `attemptId` do primeiro passo. Após um retorno OAuth,
   a conclusão pode receber `{}` e aguarda o evento assinado quando ainda não souber o item.
3. Consulte `GET /api/pluggy/status` e use o `sourceId` retornado para reconectar. Envie
   `{"sourceId":"5725c054-1f9f-4cbb-95e2-f7b500c7e165"}` no primeiro POST usando o ID
   da sua conexão fictícia. O widget recebe o item existente em `updateItem`. Depois da
   autorização, repita o segundo passo e confira que o `sourceId` permaneceu igual. A API
   responde `409` até a Pluggy registrar uma leitura posterior ao início da tentativa de reconexão.

O Swagger descreve os retornos dessas rotas. A homologação do redirecionamento OAuth
usa a instalação HTTPS configurada no [guia do Sandbox](../docs/pluggy-sandbox.md#homologação-privada-do-retorno-oauth-com-sandbox).

A prova com Meu Pluggy pessoal é feita localmente pelo titular, com registro apenas das
conclusões de cobertura. [HEM-11](https://github.com/issaahr/eora/issues/11)

### Vínculo pessoal e releitura

Para interromper as leituras de uma origem, consulte `GET /api/pluggy/status` e use o `sourceId` do próprio espaço. Por exemplo, envie `POST /api/pluggy/connections/00000000-0000-4000-8000-000000000001/disconnect` com a sessão e o cabeçalho `X-CSRF-Token` (substitua o UUID fictício pelo da origem de teste). O sucesso retorna `204` e o estado passa a `Disconnected`. Em **Importar**, a ação **Reconectar** retoma a mesma origem. A revogação do consentimento no provedor é independente.

Em uma instalação pessoal, associe o usuário provisionado com `docker compose exec backend dotnet Eora.Api.dll --assign-personal-workspace ana-teste` (login fictício). Depois, entre como titular. `GET /api/session` retorna `personalLinkEnabled`. Em Sandbox e Pluggy regular, `pluggyEnabled` habilita o widget. A sessão da demo expõe `demoEnabled`.

Envie o corpo fictício abaixo em `POST /api/pluggy/personal` com sessão e CSRF. Substitua o ID pelo item autorizado na aplicação. O código COMPE é opcional quando as contas comprovam a instituição. Para renovar, inclua o `sourceId` interno devolvido pelo vínculo anterior. O serviço retorna `409` se outra origem já representar o banco ou se as referências precisarem de reconciliação.

```json
{"itemId":"aaaa0000-0000-4000-8000-000000000001","institutionCode":"341"}
```

No lote fictício, consulte `GET /api/imports/{batchId}`. Se um item oferecer `Purchase` em `operationChoices`, envie `{"decision":"Purchase"}` em `POST /api/imports/{batchId}/items/{number}/operation`. A resposta traz `billingMonthReview` quando há um mês a decidir. `CreditCashback` registra uma receita. As opções `RecordBillPayment`, `RecordReversal` e `RecordAdjustment` registram explicitamente a decisão fora do consolidado. O estorno pode exigir corrigir a compra correspondente. A decisão acompanha a referência nos próximos lotes.

Envie `POST /api/imports/{batchId}/retry` duas vezes. Nos lotes Pluggy com cartões pendentes, o servidor consulta a origem e remapeia por conta e movimento. Uma origem em outro perfil, aguardando identificação ou com dois IDs do provedor para a mesma referência retorna `409`. Falha de leitura retorna `502`. Se a origem devolver 18 de 19 movimentos elegíveis, a resposta traz, por exemplo, `"refresh":{"reobserved":18,"missingItems":[19]}`. O número identifica o item no lote. Sua tentativa, histórico e decisões ficam preservados. Confira o ID do lote, os lançamentos e o mês já escolhido. Em revisões substituídas, `currentReviewBatch` aponta para o lote atual. Para compras sem mês, `monthIssue` distingue previsões conflitantes, fatura não recuperada e ausência de um único ciclo histórico. Na renovação, o campo opcional `mappings[].window` registra a conferência dos IDs fora da janela e das novas entradas. O [roteiro de reconexão](../docs/bank-connections.md#conferir-referências-alteradas) mostra como enviar a decisão no widget ou no vínculo pessoal. A consulta de conexões indica a origem da identificação do banco em `institutionDeclared` e informa em `canReconnect` se a sessão pode oferecer a reconexão para aquela origem.

### Revisão do mês de uma compra de cartão

Em uma sessão de teste com dados fictícios, abra uma compra estimada no Histórico ou uma
cobrança elegível em Importar. O campo de mês usa `AAAA-MM-01` no JSON como representação
do mês. O dia `01` não é um vencimento. Envie a versão retornada na consulta quando já
houver um lançamento. As requisições de escrita usam a sessão e o cabeçalho CSRF descritos
em [Acesso individual](#acesso-individual).

```http
POST /api/transaction/42/billing-month
Content-Type: application/json

{"month":"2026-11-01","version":17}
```

Em Importar, envie o mesmo corpo para
`POST /api/imports/{batchId}/items/{number}/billing-month`. Omita a versão quando a opção
do item ainda não apontar para um lançamento. Para confirmar uma previsão comum, use
`POST /api/imports/{batchId}/billing-month` com o mês e a lista de itens:

```json
{"month":"2026-11-01","items":[{"number":1,"version":17},{"number":2,"version":23}]}
```

Confira o mês escolhido no Histórico e no Resumo. Repetir a revisão com a mesma escolha
preserva o lançamento. Se outra alteração invalidar a versão consultada, recarregue a tela.

## Acesso individual

Em uma instalação nova com PostgreSQL disponível, execute `docker compose run --rm backend --migrate` para preparar as tabelas. O comando usa a conexão configurada para a API e termina após aplicar as migrations. Em um banco existente, siga o procedimento de migração com backup antes de executar esse comando.

Com o banco migrado, provisione um usuário com `docker compose exec backend dotnet Eora.Api.dll --create-user ana-teste`. Fora do Compose, execute `dotnet run --project backend/src -- --create-user ana-teste` a partir da raiz. Digite uma senha entre 8 e 1024 caracteres no prompt. O comando cria a conta e o espaço pessoal e exibe o identificador do espaço. A configuração de acesso da versão de titular único pode ser removida dos arquivos locais.

A sessão dura 30 dias a partir do login. O cookie persiste no navegador e o PostgreSQL mantém o registro de sessão. Sair revoga a sessão do navegador que efetuou a operação. O Compose guarda as chaves de proteção em volume próprio. Em outro ambiente, configure `Security__DataProtectionKeyPath` para um diretório persistente e restrinja o acesso à conta da API. Réplicas que atendem à mesma instalação devem usar o mesmo conjunto de chaves.

As rotas financeiras exigem uma sessão válida e resolvem o espaço pessoal a partir dela. A API retorna `401` sem sessão válida, `403` para identidades sem acesso e `404` quando um ID de outro espaço é usado em uma operação sobre um registro. O endpoint `/health` retorna apenas o estado de saúde.

Para usar a API, consulte `GET /api/session/csrf` e guarde o cookie retornado. Envie o campo `token` no cabeçalho `X-CSRF-Token` ao chamar `POST /api/session/login` com o usuário e a senha. Consulte `GET /api/session` para confirmar o login. Ao editar um lançamento ou chamar `POST /api/session/logout`, consulte o token novamente com o cookie de sessão e envie o cabeçalho na gravação. A API retorna `400` quando o token está ausente ou inválido.

### Respostas de erro da API

As rotas em `/api` usam `application/problem+json` nos erros gerados pela aplicação. O campo `title` traz uma mensagem curta em português. Use o status HTTP para decidir como tratar a resposta e `traceId` para relacioná-la aos logs. Erros de validação incluem `errors` por campo. Conflitos e regras de negócio podem incluir `detail`. Uma resposta `429` informa em `Retry-After` quanto esperar antes de tentar novamente.

Em desenvolvimento, consulte `GET /api/session` sem o cookie de sessão. O exemplo abaixo mostra os campos principais da resposta `401` com um identificador fictício.

```json
{
  "status": 401,
  "title": "Autenticação necessária.",
  "instance": "/api/session",
  "traceId": "identificador-de-teste"
}
```

Use o mesmo hostname para frontend e API em desenvolvimento, mesmo com portas distintas. Se forem publicados em origens HTTPS distintas, mantenha-os no mesmo site e autorize a origem exata no CORS.

### Banco com Livro-caixa existente

Pare a API e faça backup do banco antes da migração. Usando a conexão administrativa e o projeto `backend/src`, aplique primeiro `dotnet ef database update AddPersonalWorkspaces --project backend/src`. Provisione o usuário que deve receber os dados pelo comando acima. Para executar o comando dentro de um contêiner sem iniciar o servidor, use `docker compose run --rm backend --create-user ana-teste` com a imagem da versão atual.

No cliente ou processo que aplicará as demais migrations, acrescente `Options=-c eora.existing_workspace_id=<UUID_DO_ESPAÇO>` à string de conexão, mantendo a credencial no armazenamento local de segredos. Execute `dotnet ef database update --project backend/src` e remova a opção temporária da conexão ao terminar. A migração exige um espaço existente quando há dados financeiros a transferir. Contas do Livro-caixa, categorias, lançamentos por conta e recibos vão para esse espaço. Os registros do desafio em `Person` ficam separados. As antigas rotas de pessoas e transações por pessoa deixam de ser expostas pela API.

A reversão do isolamento é bloqueada se houver dados financeiros em mais de um espaço. Se precisar voltar à versão anterior nesse cenário, pare a API e restaure um backup anterior à migração em outra instância. Valide o backup antes de redirecionar a aplicação e mantenha o banco atual para preservar os dados gravados depois do backup.

## Limites da API

As rotas de negócio têm limites separados por IP e grupo de operação. Por padrão, são 120 leituras e 60 gravações por janela de 60 segundos. Configure `Security__RequestLimits__ReadsPerWindow`, `Security__RequestLimits__WritesPerWindow` e `Security__RequestLimits__WindowSeconds` conforme o ambiente. Quando a janela se esgota, a API retorna `429` com `Retry-After` em segundos. O health check usa uma rota de monitoramento separada.

O corpo da requisição tem limite padrão de 64 KiB. Configure o valor em bytes com `Security__RequestLimits__MaxBodyBytes`. Um corpo acima do limite retorna `413`.

## Logs e respostas de erro

Os erros internos da API retornam `500` com informação genérica e `traceId`. Use esse identificador para correlacionar o erro com o tipo da exceção registrado no servidor. Os logs da API omitem SQL, parâmetros de banco e URLs de requisição. No Compose local, a retenção é de até três arquivos de 10 MB por serviço.

No proxy do ambiente de uso, configure logs com status e duração. Exclua URLs brutas, parâmetros, cabeçalhos, corpos e credenciais. Defina a retenção no coletor desse ambiente.

## Migrations

Criar migration:

```bash
dotnet ef migrations add NomeDaMigration
```

Aplicar migrations:

```bash
dotnet ef database update
```

## Testes

```bash
dotnet test
```

## Documentação

Com a aplicação rodando em desenvolvimento, o Swagger fica disponível em `/swagger`.

Em uma publicação, ative o Swagger público com `Swagger__Enabled=true` e mantenha a API em
`Production`. Em `/swagger`, execute `GET /api/session/csrf`, copie o campo `token` para
`X-CSRF-Token` no login e consulte o token novamente após o login. O navegador carrega
os cookies da mesma origem. Use o token da sessão nas gravações. Os requisitos de acesso
dos endpoints financeiros continuam ativos.

### Conta manual e histórico mensal

Informe `"kind":"CreditCard"` ao cadastrar um cartão fictício em `POST /api/account`.
Em `POST /api/transaction/manual-expense`, por exemplo, informe `"transactionDate":"2026-10-20"`
e `"billingDueDate":"2026-11-10"`. A despesa entra em novembro. Se o vencimento estiver ausente,
o Livro-caixa mostra a compra pendente no mês da movimentação, sem incluí-la nos totais. Edite a
despesa com a versão atual para confirmar o vencimento. Omitir `kind` continua aceito em contas existentes.

Na rota legada `POST /api/Transaction`, crie antes uma pessoa fictícia e use o ID retornado. Envie, por exemplo, `{"personId":1,"description":"Mercado de teste","amount":"89.50","type":0}`. A resposta é `201`. Valores com mais de duas casas significativas, como `"1.005"`, ou acima de `"9999999999999999.99"` retornam `400`.

Pelo Livro-caixa, crie uma conta manual, registre uma despesa com a data da movimentação e confira o mês. Para exercitar o mesmo fluxo pelo Swagger, use dados fictícios.

| Operação | Requisição | Resultado esperado |
| --- | --- | --- |
| Criar uma conta manual | `POST /api/Account` com `{"name":"Carteira de teste"}` | `201` com o ID da conta |
| Lançar uma despesa | `POST /api/Transaction/manual-expense` com `{"accountId":1,"description":"Mercado de teste","amount":"89.50","transactionDate":"2026-10-31"}`. Use o ID retornado no passo anterior. | `201` com a despesa criada |
| Conferir o mês | `GET /api/Transaction/history?month=2026-10-01` | `200` com a despesa de 31 de outubro |
| Conferir o mês seguinte | `GET /api/Transaction/history?month=2026-11-01` | `200` com lista vazia em um banco de teste sem outros lançamentos |

O filtro `month` exige o primeiro dia do mês. O histórico usa a data informada no lançamento e inclui transações vinculadas a contas.

No Livro-caixa, use **Editar** para alterar a conta, a descrição, o valor ou a data. Se a nova data pertencer a outro mês, o histórico atualiza o mês selecionado e a despesa passa a aparecer no mês de destino. Use **Excluir** e confirme para retirar a despesa do histórico.

Pela API, `PUT /api/Transaction/manual-expense/{id}` recebe os mesmos campos usados na criação e retorna `200` com a despesa atualizada. `DELETE /api/Transaction/manual-expense/{id}` retorna `204` ao excluir. Os dois endpoints retornam `404` se o ID não identificar uma despesa manual.

Para preservar os centavos no JavaScript, envie `amount` como texto decimal com ponto e leia `amountDecimal` nas respostas de criação, edição e histórico. A API também aceita `amount` numérico na entrada e mantém esse campo numérico na resposta para compatibilidade.

### Receita manual

Para repetir uma criação manual após falha de comunicação, reenvie o mesmo corpo e o mesmo cabeçalho `Idempotency-Key`. Exemplo fictício para despesa, receita ou transferência: `Idempotency-Key: d8f8f641-7d63-49b0-86a5-31f6a31b5acf`. Com os mesmos dados, a API retorna `201` e o lançamento existente em seu estado atual. Se a mesma chave for usada com outros dados ou se o lançamento original já tiver sido excluído, a API retorna `409`. O cabeçalho é opcional para clientes existentes. O Livro-caixa o envia nas criações e o reutiliza em novas tentativas no mesmo formulário.

No Livro-caixa, selecione **Receita** e informe conta, descrição, valor e data. O lançamento entra em **Receitas** e na movimentação líquida do mês. Use **Editar** para alterar os dados e **Excluir** para remover a receita.

1. Em uma conta de teste, envie esta requisição e anote o ID retornado em HTTP 201.

   ```http
   POST /api/Transaction/manual-income
   Content-Type: application/json

   {"accountId":1,"description":"Receita de teste","amount":"125.40","transactionDate":"2026-10-31"}
   ```

2. Consulte `GET /api/Transaction/history/paged?month=2026-10-01&accountId=1`. Em uma conta sem outros lançamentos, `incomeDecimal` e `netMovementDecimal` retornam `"125.40"`.
3. Envie o mesmo corpo a `PUT /api/Transaction/manual-income/{id}` com a data `2026-11-01`. A API retorna 200 e o valor passa de outubro para novembro.
4. Envie `DELETE /api/Transaction/manual-income/{id}`. A API retorna 204 e retira a receita do total de novembro.

A edição e a exclusão retornam 404 quando o ID não identifica uma receita manual.

### Transferências e paginação

1. Cadastre duas contas fictícias e anote seus IDs. No Livro-caixa, selecione **Transferência**, preencha as duas contas e informe a data e o valor.
2. Pela API, envie `POST /api/Transaction/manual-transfer`. Exemplo com as contas 1 e 2 e data de 31 de outubro.

   ```json
   {"accountId":1,"destinationAccountId":2,"description":"Mover para reserva","amount":"50.01","transactionDate":"2026-10-31"}
   ```

3. Consulte `GET /api/Transaction/history/paged?month=2026-10-01&page=1&pageSize=20&accountId=2`. A transferência deve aparecer com os dois nomes de conta. Troque `accountId` para consultar a origem ou omita o filtro para ver o histórico consolidado.

O histórico paginado aplica o filtro antes de paginar e ordena por data e ID em ordem decrescente. A resposta traz `items`, `page`, `pageSize`, `totalCount` e os totais de todo o conjunto filtrado. A página 1 é o padrão e o tamanho padrão é 20, com máximo de 100. Se a página solicitada ficar além da última disponível, a API retorna a última página válida.

As rotas que devolvem uma lista simples também aceitam `page` e `pageSize`. Sem os parâmetros, retornam a primeira página com até 100 itens. Uma página fora do intervalo retorna uma lista vazia. Parâmetros inválidos retornam `400`. Exemplos com dados fictícios incluem `GET /api/Transaction/history?month=2026-10-01&page=2&pageSize=20`, `GET /api/Transaction?page=2&pageSize=20` e `GET /api/Transaction/person/1?page=2&pageSize=20`. Para filtros, contagem e totais do Livro-caixa, use `GET /api/Transaction/history/paged`.

A transferência aparece uma vez no histórico consolidado. Ela fica fora de receitas e despesas, reduz a movimentação líquida da origem e aumenta a do destino. Edite pelo `PUT /api/Transaction/manual-transfer/{id}` com os mesmos campos. Exclua pelo `DELETE /api/Transaction/manual-transfer/{id}`, que retorna `204`. Na interface, ambas as ações estão na linha da transferência.

### Filtrar o histórico por tipo e categoria

No histórico paginado, `type` aceita `Expense`, `Income` ou `Transfer` (respectivamente `0`, `1` e `2`). Use `categoryId` para uma categoria específica ou `uncategorized=true` para **Sem categoria**. O filtro **Todas** omite os dois parâmetros de categoria. **Sem categoria** inclui lançamentos ainda sem classificação e lançamentos cuja categoria foi removida pela pessoa.

- Com despesas de teste classificadas na categoria 1 e vinculadas à conta 1, consulte `GET /api/Transaction/history/paged?month=2026-10-01&accountId=1&type=Expense&categoryId=1&pageSize=1`. Use os identificadores da conta e da categoria criadas. Se houver duas despesas correspondentes, cada página mostra uma linha, `totalCount` vale 2 e `expenseDecimal` soma as duas.
- Troque `categoryId=1` por `uncategorized=true` para consultar as despesas da mesma conta e mês sem categoria.

Os filtros são combinados antes da contagem, dos totais e da paginação. Uma consulta válida sem correspondências retorna `200` com lista vazia e totais zerados. Tipos inválidos, IDs menores que 1 e a combinação de `categoryId` com `uncategorized=true` retornam `400`.

### Consultar totais mensais e comparação por categoria

Use `GET /api/Transaction/history/insights?month=2026-10-01` para consultar todas as contas no mês da movimentação. O parâmetro `month` é obrigatório e aceita o primeiro dia do mês. Uma data inválida ou fora do primeiro dia retorna `400`.

Em uma base descartável, crie uma conta e uma categoria fictícia chamada Mercado de teste. Use o ID da conta no corpo dos lançamentos. Atribua as duas despesas à categoria com `PUT /api/Transaction/{id}/category`.

| Rota de criação | Data da movimentação | Descrição | Valor |
| --- | --- | --- | --- |
| `POST /api/Transaction/manual-expense` | `2026-09-30` | Mercado de setembro | `"20.10"` |
| `POST /api/Transaction/manual-expense` | `2026-10-01` | Mercado de outubro | `"30.35"` |
| `POST /api/Transaction/manual-expense` | `2026-10-31` | Despesa sem categoria | `"5.10"` |
| `POST /api/Transaction/manual-income` | `2026-10-10` | Receita de outubro | `"100.00"` |

A consulta de outubro retorna `200`, com `incomeDecimal: "100.00"`, `expenseDecimal: "35.45"`, `netMovementDecimal: "64.55"` e `uncategorizedExpenseDecimal: "5.10"`. A categoria Mercado soma `"30.35"` no mês e aparece em `comparison.largestIncreases` com `changeDecimal: "10.25"`. Consulte `GET /api/Transaction/history/paged?month=2026-10-01` para conferir os totais consolidados. Filtre por `type=Expense` e pelo `categoryId` ou por `uncategorized=true` para conferir os subtotais.

Valores monetários são textos decimais em BRL. A movimentação líquida representa receitas menos despesas. Transferências próprias ficam fora desse cálculo. Um mês vazio retorna totais zerados e uma lista de categorias vazia.

A comparação existe quando ambos os meses têm receita ou despesa. Uma categoria presente em só um deles usa zero no outro. `categoryChanges` inclui altas, quedas e categorias estáveis. `largestIncreases` traz até três aumentos, do maior para o menor, com empate resolvido pelo identificador da categoria. Despesas sem categoria aparecem no total próprio. Quando falta base de comparação, `comparison` é `null`.

### Catálogo de categorias

O catálogo começa vazio. Use `POST /api/Category` pelo Swagger com um nome fictício.

```json
{"name":"  Alimentação de teste  "}
```

A resposta `201` traz o identificador interno e o nome sem os espaços nas pontas. Envie `{"name":"alimentação de teste"}` para conferir o conflito `409`. A comparação ignora maiúsculas e minúsculas, espaços nas pontas e formas Unicode canonicamente equivalentes. Nomes vazios, só com espaços ou com mais de 150 caracteres retornam `400`.

Use `GET /api/Category` para conferir a lista ordenada pelo nome normalizado. A resposta é `200`, com uma lista vazia se ainda não houver categorias.

### Classificar um lançamento

Para editar, excluir ou classificar um lançamento, leia o campo `version` do histórico e envie o valor como cabeçalho `X-Transaction-Version`. Por exemplo, se o registro fictício retornou `"version":742`, use `X-Transaction-Version: 742`. Sem essa informação a API retorna `400`. Se outra gravação mudou o lançamento, a API retorna `409`. Consulte o histórico novamente antes de revisar ou repetir a operação.

Crie uma categoria e um lançamento de teste vinculado a uma conta. Use o ID do lançamento em `PUT /api/Transaction/{id}/category` e o ID retornado pelo catálogo no corpo da requisição.

```json
{"categoryId":1}
```

A resposta `200` traz `transactionId`, `categoryId`, `categoryName`, `categoryManuallySet` e a nova `version`. Envie o ID de outra categoria para trocar o vínculo ou `{"categoryId":null}` para limpá-lo. O campo `categoryId` é obrigatório. Omiti-lo ou usar um ID menor que 1 retorna `400`. Uma categoria inexistente ou um ID fora do Livro-caixa retorna `404`.

Consulte `GET /api/Transaction/history/paged?month=2026-10-01` usando o mês do lançamento. O item traz a categoria efetiva e a indicação de decisão manual. Uma transação ainda sem decisão tem `categoryManuallySet: false`. Depois de limpar a categoria manualmente, `categoryId` e `categoryName` ficam nulos e `categoryManuallySet` fica verdadeiro. A operação vale para lançamentos de qualquer origem vinculados a uma conta.

### Revisar classificações no Livro-caixa

1. Importe o [CSV fictício](../frontend/public/modelo-importacao.csv) conforme o [fluxo de planilha](#importar-csv-ou-excel). Confirme o lote em contas de teste. A despesa bancária de R$ 83,42 fica disponível em outubro de 2026.
2. Consulte `GET /api/transaction/history/paged?month=2026-10-01&pendingCategoryReview=true`. Cada despesa importada sem revisão traz `id`, `version` e a categoria sugerida em `categoryId` e `categoryName`, quando houver. A fila é paginada e respeita os outros filtros do histórico.
3. Crie a categoria fictícia Mercado e envie seu ID em `PUT /api/transaction/{id}/category`, com os cabeçalhos de versão e CSRF. Para confirmar uma sugestão, envie o `categoryId` retornado na fila. Para manter a despesa sem categoria, envie `{"categoryId":null}`.
4. Consulte a fila novamente para verificar que a despesa revisada saiu da lista. Se escolheu Mercado, verifique os R$ 83,42 nessa categoria em `GET /api/transaction/history/insights?month=2026-10-01` e em `GET /api/category-limits/usage?month=2026-10-01` após cadastrar um limite para a categoria.

### Verificação relacional da classificação

Use apenas um PostgreSQL descartável com as migrations aplicadas. Siga o fluxo de sessão e CSRF descrito acima e crie uma conta vazia com `POST /api/Account`. Substitua `1` pelo ID retornado na cláusula `WHERE` da carga. A consulta usa o espaço pessoal da própria conta e deve inserir 22 registros. A origem nula simula um lançamento de conta que chegou por ingestão sem passar pela criação manual nesta etapa do MVP.

```sql
WITH fixture(description, kind, amount, transaction_date, origin) AS (
    VALUES ('Despesa de ingestão fictícia', 'Expense', 3.02, DATE '2026-10-01', NULL),
           ('Receita de controle', 'Income', 99.00, DATE '2026-10-03', 'Manual')
    UNION ALL
    SELECT 'Despesa manual fictícia ' || n, 'Expense', 1.00, DATE '2026-10-03', 'Manual'
    FROM generate_series(1, 20) AS samples(n)
)
INSERT INTO "Transactions" (
    "AccountId", "WorkspaceId", "Description", "Type", "Amount", "TransactionDate", "CreatedAt", "Origin"
)
SELECT account."Id", account."WorkspaceId", fixture.description, fixture.kind, fixture.amount,
       fixture.transaction_date, NOW(), fixture.origin
FROM "Accounts" AS account
CROSS JOIN fixture
WHERE account."Id" = 1;
```

Consulte o mês da carga com o filtro da conta, `type=Expense` e `uncategorized=true`. A primeira página traz 20 despesas manuais e a segunda traz a despesa de ingestão fictícia. O total de despesas é `"23.02"` nas duas páginas. Atribua uma categoria à despesa da segunda página e repita a consulta. O total passa para `"20.00"` e a resposta volta à página 1. Depois de limpar a categoria, confira o total original e `categoryManuallySet: true` no registro da segunda página.

### Limites recorrentes por categoria

Use uma sessão autenticada e obtenha o token CSRF para cada gravação, conforme o [fluxo de acesso individual](#acesso-individual). Crie a categoria fictícia **Mercado** com `POST /api/Category` e use o ID retornado. O exemplo usa o ID `1`.

| Operação | Requisição | Resultado esperado |
| --- | --- | --- |
| Criar | `POST /api/category-limits` com `{"categoryId":1,"amount":"500.25"}` | `201` com `Location` apontando para a consulta do limite. |
| Listar | `GET /api/category-limits` | `200` e lista dos limites do espaço, ordenada por categoria. |
| Consultar | `GET /api/category-limits/1` | `200` com `categoryId`, `categoryName`, `amountDecimal: "500.25"` e `version`. |
| Editar | `PUT /api/category-limits/1` com `{"amount":"550.75"}` e o cabeçalho `X-Category-Limit-Version` | `200` com o valor atualizado e uma nova versão. |
| Remover | `DELETE /api/category-limits/1` com o cabeçalho `X-Category-Limit-Version` | `204`. Uma nova consulta ao item retorna `404`. |

Use no cabeçalho o UUID retornado em `version` na leitura do teto ou no item do consumo mensal. Por exemplo, use `X-Category-Limit-Version: a6bafb84-03ab-4bf6-9415-2adece04a091` se esse for o valor consultado. Cabeçalho ausente ou inválido retorna `400`. Se outra sessão editar ou recriar o teto após a leitura, a versão antiga retorna `409`. Consulte o teto atualizado antes de editar ou confirmar uma exclusão novamente.

Cada categoria aceita um único limite por espaço pessoal. Repetir a criação retorna `409`. Acesso a um limite ou categoria de outro espaço retorna `404`, como ocorre para um registro inexistente. A API aceita um número JSON ou texto decimal com ponto, até duas casas decimais e até dezesseis dígitos antes do ponto. Um valor inválido retorna `400`. O teto vigente é recorrente e o cadastro independe do mês. A remoção do teto preserva a categoria e seus lançamentos.

### Consumo mensal dos limites

Com uma sessão autenticada, consulte `GET /api/category-limits/usage?month=2026-10-01`. Informe o primeiro dia do mês. A API retorna `400` se a data estiver ausente, inválida ou apontar para outro dia do mês. A resposta `200` usa o teto recorrente vigente e contém uma lista vazia quando o espaço não tem limites.

Para reproduzir com dados fictícios, cadastre um teto de R$ 500 para **Mercado**. Lance uma despesa de R$ 450 em outubro e classifique-a nessa categoria usando o [fluxo acima](#classificar-um-lançamento). A consulta retorna o seguinte item, com o ID da categoria usada.

```json
{
  "month": "2026-10-01",
  "items": [
    {
      "categoryId": 1,
      "categoryName": "Mercado",
      "amountDecimal": "500.00",
      "spentDecimal": "450.00",
      "remainingDecimal": "50.00",
      "exceededDecimal": "0.00",
      "version": "a6bafb84-03ab-4bf6-9415-2adece04a091"
    }
  ]
}
```

Acrescente uma despesa de R$ 100 à mesma categoria. Consulte de novo e confira `spentDecimal: "550.00"`, `remainingDecimal: "0.00"` e `exceededDecimal: "50.00"`. Mova essa despesa para outra categoria para conferir o recálculo na consulta seguinte. Em um mês sem despesas de Mercado, o teto continua em R$ 500 e o gasto volta a zero. A consulta usa a mesma agregação do Resumo e soma apenas despesas categorizadas do espaço, de todas as contas e origens registradas.

### Verificação relacional de faturas

Use um PostgreSQL descartável com as migrations aplicadas. Crie uma conta fictícia para o cartão e uma categoria com teto de R$ 500. Substitua os IDs `1` pela conta e pela categoria retornadas pela API. A carga deve gravar quatro despesas já normalizadas no mesmo espaço pessoal. A data original é 30/11/2026, e cada cobrança tem seu próprio vencimento.

```sql
WITH fixture(description, amount, due_date) AS (
    VALUES ('Compra à vista fictícia', 50.25, DATE '2026-12-10'),
           ('Parcela fictícia 1/3', 300.00, DATE '2026-12-10'),
           ('Parcela fictícia 2/3', 300.00, DATE '2027-01-10'),
           ('Parcela fictícia 3/3', 300.00, DATE '2027-02-10')
)
INSERT INTO "Transactions" (
    "AccountId", "WorkspaceId", "CategoryId", "Description", "Type", "Amount",
    "TransactionDate", "BillingDueDate", "CreatedAt"
)
SELECT account."Id", account."WorkspaceId", category."Id", fixture.description,
       'Expense', fixture.amount, DATE '2026-11-30', fixture.due_date, NOW()
FROM "Accounts" AS account
JOIN "Categories" AS category ON category."WorkspaceId" = account."WorkspaceId"
CROSS JOIN fixture
WHERE account."Id" = 1 AND category."Id" = 1;
```

Confira gastos de R$ 0 em novembro, R$ 350,25 em dezembro, R$ 300 em janeiro e R$ 300 em fevereiro. Compare `/api/category-limits/usage`, `/api/transaction/history/insights` e `/api/transaction/history/paged` com o filtro do mesmo mês. O histórico retorna a data original em `transactionDate` e o vencimento em `billingDueDate`. Registre o pagamento fictício de R$ 350,25 como transferência para a conta do cartão em dezembro. Os gastos permanecem iguais.

A carga simula a saída da ingestão para validar o cálculo local. O preenchimento do vencimento e a identificação do pagamento na ingestão pertencem às entregas do contrato e dos adaptadores.

### Monitorar e reprocessar importações

Um adaptador autorizado usa `IImportService.RecordAsync` para registrar de 1 a 100 movimentos de uma origem do espaço. O registro devolve o ID do lote. A execução sob demanda usa `ProcessAsync` com esse ID. A API autenticada permite operar os lotes já registrados. Para gravações, use o cookie de sessão e o token [CSRF](#acesso-individual).

| Operação | Requisição | Resultado esperado |
| --- | --- | --- |
| Listar | `GET /api/imports?page=1` | `200` com `page`, até 50 lotes em `items` e `hasNext` para consultar lotes anteriores. A primeira página é o padrão. |
| Consultar | `GET /api/imports/{batchId}` | `200` com itens, tentativas, motivos e correspondências atuais. |
| Processar | `POST /api/imports/{batchId}/retry` | `200` com o resultado da execução. Os itens concluídos mantêm os IDs. |
| Confirmar duplicata | `POST /api/imports/{batchId}/items/1/resolve` com `{"decision":"MatchExisting","transactionId":42}` | `200` e referência vinculada ao lançamento 42, que precisa constar nas correspondências atuais. |
| Manter distinto | Mesma rota com `{"decision":"KeepSeparate"}` | `200` e lançamento novo com ID próprio. |
| Confirmar vencimento | `POST /api/imports/{batchId}/items/{number}/billing-date` com `{"billingDueDate":"2026-12-10"}` | `200` com o resultado da reconciliação da cobrança pendente da planilha. Repetir a mesma data preserva o resultado. |

Lotes de outro espaço retornam `404`. Uma decisão sobre item já resolvido ou uma correspondência que mudou retorna `409`. Os resultados preservam os motivos por item, inclusive operações alteradas na origem e pagamentos que aguardam a cobertura da fatura.

### Importar CSV ou Excel

Quando um item importado sinalizar `SourceMovementChanged` e retornar `sourceChange`, compare os campos
`current` e `proposed`. Envie `POST /api/imports/{lote}/items/{número}/source-change` com
`{"acceptUpdate":true,"version":123}` para aplicar valor, data e vencimento. Use `false` para manter o
lançamento e reconhecer essa versão da origem. Substitua `123` pela versão da consulta. Uma versão
desatualizada retorna `409`. A revisão mantém o ID e a categoria do lançamento.
Para corrigir um lançamento de planilha, consulte o histórico, copie seu ID e sua versão e envie
`PUT /api/transaction/{id}/imported` com o cookie de sessão, `X-CSRF-Token`, `X-Transaction-Version`
e o corpo `{"description":"Mercado do sábado","transactionDate":"2026-10-03","amount":"48.19"}`.
A API retorna `204`. Uma edição concorrente ou alteração manual de valor bancário retorna `409`.
Uma leitura que muda uma descrição corrigida pode ser revisada no mesmo fluxo de mudança da origem.

Quando um lançamento manual já foi vinculado à importação, a exclusão pela rota manual também o risca e permite restaurá-lo no Livro-caixa.

Uma correspondência bancária confirmada marca o lançamento com `isBankLinked`. Por exemplo, após vincular uma despesa manual de R$ 50,25 à compra do cartão, tentar gravar R$ 49,99 pela edição manual retorna `409`. Uma sugestão pendente permite continuar editando.

Por exemplo, ao manter R$ 18,22 depois de a origem enviar R$ 21,53, a revisão de uma
leitura posterior que altere apenas a data propõe o novo dia e preserva R$ 18,22.
Se um lote mais recente contiver outra observação válida já processada para a mesma referência,
o lote anterior retorna `SourceChangeSuperseded` sem `sourceChange`. Use o lote mais recente
para revisar a alteração. Enviar uma decisão no lote superado retorna `409`.

Consulte os [cabeçalhos e modelos fictícios](../docs/spreadsheet-import.md). Cadastre as contas **Conta corrente** e **Cartão** no mesmo espaço e anote os IDs retornados. Os endpoints aceitam `multipart/form-data` e usam o cookie de sessão e o cabeçalho `X-CSRF-Token`, conforme o [acesso individual](#acesso-individual).

| Operação | Rota `POST` | Campos do formulário | Resposta `200` |
| --- | --- | --- | --- |
| Inspecionar | `/api/imports/spreadsheet/inspect` | `file`, `sheet` opcional | Abas visíveis, aba selecionada, valores da coluna `conta` e contagem de linhas. |
| Gerar prévia | `/api/imports/spreadsheet/preview` | `file`, `sheet` quando aplicável, `mapping` | Linhas com número original, erros por campo, avisos, `amountDecimal`, total aceito, indicador `incomplete` e `previewToken` se houver linhas aceitas em uma prévia completa. |
| Confirmar | `/api/imports/spreadsheet/confirm` | Mesmos campos da prévia e `previewToken` | Resultado do lote no contrato de `/api/imports/{batchId}`. |

Em `mapping`, envie texto JSON. Para uma conta única use `{"mode":"SingleAccount","accounts":[{"accountId":1,"kind":"BankAccount"}]}`. Para mapear a coluna, use `AccountColumn` com o `label` de cada valor vinculado. Linhas sem vínculo entram na prévia com erro. O tipo de vínculo é `BankAccount` ou `CreditCard`. A prévia expira em 30 minutos. Um token expirado ou incompatível com o arquivo, aba, mapeamento ou espaço retorna `409`. Arquivos ilegíveis ou mapeamentos inválidos retornam `400`. O limite padrão do corpo multipart inteiro é de 64 KiB.

Um tipo incompatível com os vínculos já confirmados retorna `409`. A chave do lote considera o arquivo, a aba e os destinos das linhas aceitas. Cada confirmação usa o token da prévia do próprio mapeamento. Se o lote anterior ainda puder aplicar um item que diverge da prévia atual, a confirmação retorna `409` e preserva o lote e o Livro-caixa. Informe `operacao` com `pagamento_fatura` para encaminhar um pagamento à revisão sem incluí-lo nas despesas.

Exemplo no PowerShell, a partir da raiz, após o login e com `$csrfToken` e `$cookieJar` obtidos na sessão autenticada. Substitua os IDs das contas pelos retornados no seu ambiente fictício.

```powershell
$base = 'http://localhost:8080/api/imports/spreadsheet'
$file = '@frontend/public/modelo-importacao.csv'
$mapping = '{"mode":"AccountColumn","accounts":[{"label":"Conta corrente","accountId":1,"kind":"BankAccount"},{"label":"Cartão","accountId":2,"kind":"CreditCard"}]}'
$headers = @('-b', $cookieJar, '-H', "X-CSRF-Token: $csrfToken")
$fields = @('-F', "file=$file", '--form-string', "mapping=$mapping")
curl.exe -fsS @headers -F "file=$file" "$base/inspect"
$preview = curl.exe -fsS @headers @fields "$base/preview" | ConvertFrom-Json
$preview.rows | Format-List
curl.exe -fsS @headers @fields --form-string "previewToken=$($preview.previewToken)" "$base/confirm"
```

Em um espaço sem lançamentos correspondentes, o modelo aplica três movimentos e encaminha a compra sem vencimento para revisão. Repita a confirmação e confira o mesmo `batch.id`. No Livro-caixa, a despesa de R$ 83,42 e a receita de R$ 1.800,00 pertencem a outubro. A compra de R$ 50,25 pertence a novembro.

Para completar o exemplo, confirme `2026-12-10` no quarto item desse lote. Consulte dezembro e confira uma única compra de R$ 12,34. Uma data anterior à compra retorna `400`. Um item incompatível ou outro vencimento para uma cobrança já confirmada retorna `409`.

### Cadastrar e editar metas de economia

Com sessão autenticada e o cabeçalho CSRF descrito acima, gere um UUID para o cabeçalho
`Idempotency-Key` e envie `POST /api/savings-goals` com
`{"name":"Reserva de viagem","targetAmount":"1200.00","targetDate":"2027-05-31"}`.
Se a resposta se perder, repita a requisição com a mesma chave e o mesmo corpo. A resposta traz
a meta já cadastrada. Reutilizar a chave com outro corpo retorna `409`.
Consulte a lista em `GET /api/savings-goals` ou a meta em `GET /api/savings-goals/{id}`.
Para alterar nome, valor ou prazo, envie os três campos em `PUT /api/savings-goals/{id}`
com o cabeçalho `X-Savings-Goal-Version` retornado no campo `version` da última consulta.
O ritmo mensal inclui o mês corrente em America/Fortaleza e o mês do prazo e arredonda para cima ao centavo.

### Registrar e corrigir aportes

1. Crie a meta fictícia de R$ 1.200,00 acima. Opcionalmente, transfira R$ 300,00 entre duas contas próprias fictícias pelo endpoint `POST /api/transaction/manual-transfer`.
2. Consulte `GET /api/savings-goals/available-transfers?page=1` para escolher o ID interno de uma transferência sem aporte. Use `sourceAccountName` e `destinationAccountName` para distinguir as contas. Gere um UUID para o aporte e envie `PUT /api/savings-goals/{id}/contributions/{uuid}` com `{"amount":"300.00","transferId":123}`, substituindo o ID de exemplo. Para aporte avulso, use `null` como `transferId`. Repita a mesma URL e o mesmo corpo se precisar tentar o registro novamente.
3. Consulte `GET /api/savings-goals/{id}` para verificar R$ 300,00 reservados, 25% do alvo e R$ 900,00 restantes. Consulte `GET /api/savings-goals/{id}/contributions` para recuperar a versão de cada aporte.
4. Corrija o aporte com `PUT` na mesma URL, usando `X-Savings-Goal-Version` com a versão do aporte. Envie `transferId: null` para desvinculá-lo. A exclusão de uma transferência vinculada retorna `409` até que o aporte seja desvinculado.
5. Compare entradas e saídas com o Livro-caixa. O aporte é uma reserva explícita e a transferência própria segue fora desses totais.
6. Para retirar o aporte do progresso, envie `PUT /api/savings-goals/{id}/contributions/{uuid}/cancellation`
   sem corpo e com `X-Savings-Goal-Version` da última consulta do aporte. A resposta `204` confirma o
   cancelamento. O aporte continua na lista com `cancelledAt`, e a transferência volta a ficar disponível.
   Reenviar o registro original do aporte cancelado retorna `409`.

### Verificar reconciliação no PostgreSQL

A primeira origem importa R$ 83,42, o usuário corrige a categoria e a segunda origem envia a mesma compra mais uma despesa de R$ 12,01. O teste confirma a correspondência pela API e verifica os mesmos R$ 95,43 de despesa e os mesmos R$ 83,42 de consumo do limite após reprocessar.

Antes de executar os comandos, crie um **banco PostgreSQL descartável, novo e vazio** para esta execução. Aponte `ConnectionStrings__DefaultConnection` para ele no ambiente do terminal. O worker escolhe a próxima conexão agendada entre os espaços do perfil. Em um banco reutilizado, uma conexão fictícia antiga pode ser processada antes da conexão do teste. [Procedimento de verificação](../docs/ingestion-contract.md#verificação-no-postgresql)

```powershell
dotnet ef database update --project backend/src
$env:EORA_TEST_INGESTION_POSTGRES = $env:ConnectionStrings__DefaultConnection
dotnet test backend/tests/Eora.Api.Tests/Eora.Api.Tests.csproj --filter FullyQualifiedName~ImportReconciliationTests
Remove-Item Env:EORA_TEST_INGESTION_POSTGRES
```

## Lançamentos importados riscados

Em um espaço de teste, importe duas compras fictícias e consulte o Livro-caixa do mês. Use o ID e a versão de uma linha com `isImported: true`. Envie as gravações com a sessão autenticada, o cabeçalho `X-CSRF-Token` e `X-Transaction-Version` devolvido no campo `version`.

| Operação | Requisição de exemplo |
| --- | --- |
| Consultar outubro | `GET /api/transaction/history/paged?month=2026-10-01` |
| Riscar a linha com ID fictício 42 | `PUT /api/transaction/42/stricken` com `{"isStricken":true}` |
| Localizar a linha riscada e sua versão atual | `GET /api/transaction/history/paged?month=2026-10-01&stricken=true` |
| Restaurar a mesma linha | `PUT /api/transaction/42/stricken` com `{"isStricken":false}` |

O sucesso retorna 204. Uma versão desatualizada que alteraria o estado retorna 409. Uma transferência vinculada a um aporte exige desvinculação antes de riscar. Na releitura, uma referência já identificada conserva a decisão. Uma possível correspondência com um lançamento riscado aparece na revisão de importação para confirmação. A restauração preserva a categoria e a identidade originais.

### Meses do seletor

Com uma sessão autenticada e lançamentos fictícios ativos em outubro e novembro de 2026, consulte `GET /api/transaction/history/months?year=2026`. A resposta é `[10,11]`. A lista usa o mês de competência do Livro-caixa em todas as contas do espaço pessoal. Um ano sem lançamentos retorna `[]`. Ano ausente ou fora de 1 a 9999 retorna HTTP 400.

### Revisão de duplicata substituída

Se dois lotes observarem a mesma compra fictícia por R$ 100 e depois R$ 120, consulte
`GET /api/imports/{loteAnterior}`. O item superado indica `SourceChangeSuperseded` e
`currentReviewBatch` aponta para a revisão atual. Enviar `{"decision":"KeepSeparate"}` a
`POST /api/imports/{loteAnterior}/items/1/resolve` devolve 409. Abra o lote atual para decidir.

### Revisar correspondências e datas de cartão

Para um item fictício com 21 correspondências, `GET /api/imports/{batchId}` traz as 20 primeiras e `hasMoreMatches: true`. Se a última tem ID 42, consulte `GET /api/imports/{batchId}/items/1/matches?afterId=42`. Use o ID escolhido em `POST /api/imports/{batchId}/items/1/resolve` com `{"decision":"MatchExisting","transactionId":43}`. A API revalida o vínculo e responde com 409 se a revisão ou a correspondência mudou.

Se uma compra de outubro tem previsão de fatura para novembro, revise a fatura para dezembro antes de mover a compra para dezembro no Livro-caixa. Uma data posterior ao vencimento confirmado também requer correção.

Contas criadas pelo conector incluem a instituição e o ID interno, por exemplo `Conta Banco Aurora (#42)`. Na atualização, contas com o nome genérico antigo e uma única origem Pluggy recebem o mesmo formato.
