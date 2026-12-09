# Decisões técnicas

O repositório mantém a base do desafio técnico. O [escopo do MVP](project-scope.md) descreve o comportamento que orienta a evolução do código.

## Arquitetura em camadas

Controllers recebem requisições HTTP. DTOs e Validators definem e validam os contratos de entrada. Services coordenam as operações e aplicam as regras de negócio. Entities e Data representam o modelo e seu mapeamento no banco.

`ILedgerReadService` concentra a leitura do Livro-caixa e os agregados mensais. `ITransactionService` concentra gravações e classificação. As consultas mensais compartilham a seleção de período em `LedgerQueries`.

Os serviços e telas do cadastro por pessoa foram retirados. O mapeamento de persistência legado ainda existe para preservar instalações que passaram pelas migrations do desafio. Antes de alterar esse schema, verifique se existem registros legados e defina a migração a partir desse estado.

Para inventariar um banco existente, consulte `SELECT count(*) FROM "People";` e
`SELECT count(*) FROM "Transactions" WHERE "PersonId" IS NOT NULL;` com acesso de leitura.
Registre apenas as contagens. Se houver registros, defina com o responsável a retenção ou o
arquivamento antes de remover tabelas ou colunas. Preserve os redirecionamentos das antigas URLs do frontend.

---

## Frontend

### Componentização e estado

A aplicação frontend utiliza componentes React separados por domínio, hooks para centralização de lógica de estado e services para comunicação com a API.

As validações dos formulários são realizadas utilizando React Hook Form integrado ao Zod.

---

## Persistência

### PostgreSQL

O projeto utiliza PostgreSQL como banco de dados relacional.

A escolha foi motivada pela integração com o Entity Framework Core e pelo amplo uso da tecnologia em aplicações corporativas.

### Entity Framework Core

O mapeamento objeto-relacional foi realizado utilizando Fluent API (`IEntityTypeConfiguration<T>`), mantendo as entidades livres de detalhes de persistência.

---

## Validação

As validações foram divididas em dois níveis.

### FluentValidation

Valida a estrutura dos dados de entrada, incluindo campos obrigatórios, limites de tamanho, valores positivos e enums válidos.

### Services

Aplicam regras que dependem do domínio ou do banco de dados. No MVP, a transação deve estar vinculada a uma conta válida do espaço financeiro.

---

## Identidade e acesso

Usuários são provisionados individualmente. Cada usuário tem um espaço pessoal. A sessão autenticada define o espaço das consultas e gravações. O PostgreSQL também restringe vínculos entre lançamentos, contas e categorias ao mesmo espaço. O catálogo e as chaves de idempotência são escopados por espaço.

A sessão do navegador tem validade fixa de 30 dias e pode ser revogada no servidor. O PostgreSQL guarda o hash do identificador aleatório da sessão. O navegador recebe um cookie protegido pelo ASP.NET Core. As chaves de proteção sobrevivem à recriação da API em um volume separado no Compose. A interface consulta a sessão novamente ao retomar a aba e remove a tela privada se o servidor rejeitar o acesso ou se a verificação falhar.

O núcleo familiar terá escopo próprio em uma entrega futura. A participação em um núcleo não concede acesso ao Livro-caixa pessoal nem às conexões bancárias dos membros.

## Regras de negócio

### Rules

Regras reutilizáveis que não dependem de infraestrutura foram isoladas na pasta `Rules`, permitindo reutilização e testes unitários independentes.

---

## Tratamento de erros

Foi implementado um middleware global de tratamento de exceções para centralizar as respostas de erro da API e evitar repetição de código nos controllers.

---

## Modelo financeiro do MVP

### Identidade e origem

Contas e transações têm identidade interna. As referências externas ficam associadas à origem para rastreabilidade e reconciliação. Uma troca de provedor permite vincular os movimentos à mesma conta interna e preservar transações conciliadas, correções e aportes. [Contrato de ingestão](https://github.com/issaahr/eora/issues/12) · [Reconciliação](https://github.com/issaahr/eora/issues/14)

### Datas

A conta interna guarda a classificação usada por entradas manuais e importadas. A migração
aproveita classificações de ingestão que concordam. Contas sem classificação coerente mantêm o
estado `Unclassified`. Uma despesa manual de cartão sem vencimento aparece como pendente no
Livro-caixa e só entra no consolidado quando o vencimento é confirmado.

O Livro-caixa conserva a data da compra em `TransactionDate`. Para consolidar uma despesa de cartão importada, usa primeiro o mês revisado e, na ausência dele, o mês do vencimento confirmado. Uma previsão sozinha permite localizar a compra pendente no histórico. Por exemplo, uma compra de outubro com previsão para novembro aparece no histórico de novembro com impacto zero no total. Se o usuário revisar o mês para dezembro, a despesa passa a compor dezembro e a data da compra continua em outubro. Cada parcela segue a própria fatura. [Contrato de ingestão](ingestion-contract.md#cobranças-de-cartão-e-mês-do-consolidado)

### Classificação

`CategoryId` guarda o vínculo com a categoria interna. A operação de classificação manual grava `CategoryManuallySet` mesmo quando a categoria é removida. Assim, a ingestão pode distinguir uma escolha explícita de um lançamento que ainda pode receber sugestão. [Revisão de classificações](https://github.com/issaahr/eora/issues/16)

### Valores monetários

Valores financeiros utilizam `decimal` no backend, evitando problemas de precisão comuns ao tipo `double`.

No Livro-caixa, o formulário converte a vírgula do formato brasileiro em ponto e envia o valor como texto decimal. A API usa `decimal` para validar e persistir o valor. A edição e a formatação da tabela usam `amountDecimal` da resposta para preservar os centavos.

### Entrada e sincronização

A conexão bancária ou o lote de planilha determina o espaço pessoal de destino por um vínculo persistido pelo servidor. O lançamento manual e a ingestão compartilham as regras financeiras. O conector bancário e o importador de planilhas traduzem entradas externas para um contrato comum. Autenticação, paginação, eventos e tipos de resposta específicos do Pluggy ficam no conector. [Sincronização com o Pluggy](https://github.com/issaahr/eora/issues/13)

O [contrato interno de ingestão](ingestion-contract.md) define os campos normalizados, as referências da origem e os estados de confirmação da fatura.

A API resolve o perfil uma vez no startup. As capacidades da sessão, o widget, o simulador, o worker e os endpoints usam essa decisão. Uma origem Pluggy guarda o canal e a instituição verificada ou declarada. O PostgreSQL serializa a decisão no espaço e tem índice único por espaço e instituição. Uma tentativa de widget guarda o canal e verifica item, usuário da tentativa e retorno assinado. O token de criação solicita `avoidDuplicates`.

Uma falha de validação da configuração bancária desabilita o conector naquela inicialização.
A sessão informa a indisponibilidade para a página Importar e o log identifica a opção
a corrigir. O worker e as rotas Pluggy só são registrados para uma configuração válida.

O Sandbox usa a identidade de seu conector fictício. Nos canais reais, o adaptador lê o código COMPE das contas quando os dados convergem e pede confirmação quando falta uma identidade única. O conector pessoal representa o intermediário. A troca do item pessoal conserva a origem interna e o registro dos itens anteriores. Referências ambíguas exigem conferência antes de retomar a leitura. [Migração e autorização](bank-connections.md)

Desconectar uma origem interrompe as leituras locais e preserva as contas, os lançamentos e as referências externas. A desconexão e as decisões de ingestão usam a mesma trava do espaço no PostgreSQL. Cada transação da leitura confere a concessão do worker ou a versão do vínculo antes de gravar. Uma resposta tardia do provedor perde o direito de alterar o Livro-caixa. Uma reconexão explícita verifica a continuidade da origem.

O worker abre um escopo novo e resolve o espaço a partir do vínculo. O webhook assinado guarda os identificadores necessários para deduplicação e agenda nova leitura. Eventos repetidos reaproveitam o agendamento existente. A carga inicial e os sinais de atualização releem a janela disponível. Entre sinais, a leitura incremental usa a data de criação no provedor e uma sobreposição. Uma tentativa só avança o marcador após concluir as páginas e seus lotes. [README do backend](../backend/README.md#api-de-conexões-bancárias)

`PluggyWireValues` concentra a tradução dos códigos textuais da API. As decisões de ingestão
usam os enums do Eora para direção, tipo de conta e liquidação, e os enums do adaptador para
operações e estados específicos do Pluggy. Um código de operação desconhecido é distinto de
um campo ausente, pois a ausência pode permitir a classificação pela direção onde previsto.
Por exemplo, `DEBIT` é lido como `IngestionDirection.Debit` antes da classificação do movimento.

### Lotes e reprocessamento

Os motivos do item e os códigos das pendências permanecem tipados até a serialização. A API
publica os nomes dos enums como texto. Importar usa tipos fechados para os códigos conhecidos
e oferece uma mensagem genérica quando recebe um código que ainda não conhece.

O Livro-caixa guarda o mês revisado, a previsão e o vencimento como evidências distintas. O mês
revisado e as decisões são gravados na mesma transação PostgreSQL. O registro distingue
associação, confirmação e correção pelo usuário e o desfecho da previsão pela origem. Conserva
quando disponível a evidência e a versão que
motivaram a previsão. O vencimento informado pela origem ainda é usado na conciliação dos
pagamentos. A revisão manual do mês não atribui um dia de vencimento.

Adaptadores autorizados registram o lote e seus itens no PostgreSQL antes de solicitar a execução sob demanda por ID. A área Importar consulta os resultados por espaço e chama a mesma operação para reprocessar. Cada item grava seu resultado e o vínculo com o Livro-caixa na mesma transação. Decisões de ingestão concorrentes são serializadas por espaço, e a identidade de origem tem unicidade no banco. Uma interrupção mantém os itens já concluídos e permite repetir os demais.

Riscar um lançamento importado mantém o registro e os vínculos de ingestão no espaço. O histórico ativo, os limites e o resumo usam apenas lançamentos visíveis. O PostgreSQL impede vincular aportes a transferências riscadas e impede riscar uma transferência enquanto existir aporte vinculado. A restauração reutiliza o registro e sua classificação.

A confirmação do vínculo com uma origem bancária torna o valor somente para leitura na edição manual. Uma sugestão de duplicidade ainda permite editar o valor. A API serializa a edição manual com a conciliação no espaço para que operações simultâneas respeitem a confirmação.

Cada referência aplicada preserva a identidade e as correções do lançamento. Alterações de valor, data, conta, tipo ou vencimento na origem seguem para revisão. Uma alteração na descrição que o titular editou segue para revisão. A referência guarda a descrição observada para distinguir uma releitura de uma nova proposta. As sugestões da origem preservam as decisões do titular. Uma referência associada a um lançamento excluído permanece registrada para evitar recriação automática. Referências distintas que podem apontar para a mesma operação aguardam decisão explícita.

Na mesma conexão bancária, uma referência nova pode abrir revisão por coincidência da descrição
normalizada e dos campos de correspondência de conta, valor, tipo e data ou fatura. Transações
distintas do mesmo lote conservam referências próprias. A revisão de alterações compara valor,
data e vencimento do lançamento vinculado e usa a versão do Livro-caixa para gravar a decisão.
Mudanças de conta, tipo e pagamentos com evidência insuficiente continuam em revisão.

O reprocessamento pula itens que aguardam decisão sobre uma possível duplicata. A consulta do lote apresenta as correspondências atuais. Se elas mudarem, o usuário ainda pode decidir manter o movimento distinto.

Um worker pode buscar lotes pendentes no PostgreSQL quando houver necessidade de sincronizações agendadas ou importações maiores. Volume, duração e concorrência orientam a escolha de infraestrutura de fila. [Decisão da HEM-14](https://github.com/issaahr/eora/issues/14)

O Pluggy deriva a identidade de cada lote do conteúdo e do marcador da última leitura concluída.
O marcador fica fixo durante a retomada e avança após concluir a leitura. Uma nova leitura pode
reobservar valores que já apareceram em um lote de um ciclo anterior.

O PostgreSQL atribui uma ordem aos lotes. A ordem do lote e o número do item identificam a
observação mais recente processada de cada referência. A decisão de alteração verifica essa ordem
e a versão do lançamento dentro da transação do espaço. A migration preenche a ordem dos lotes
existentes pela data de criação, com desempate por identificador, e reconstrói a observação mais
recente a partir dos itens já processados.

---

## Docker

O ambiente de desenvolvimento utiliza Docker Compose contendo:

- PostgreSQL;
- Backend;
- Frontend.

Também foram configurados:

- volume persistente para o banco;
- health check do PostgreSQL;
- aplicação automática das migrations durante a inicialização da API em ambiente de desenvolvimento.
