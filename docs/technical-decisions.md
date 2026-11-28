# Decisões técnicas

O repositório mantém a base do desafio técnico. O [escopo do MVP](project-scope.md) descreve o comportamento que orienta a evolução do código.

## Arquitetura em camadas

Controllers recebem requisições HTTP. DTOs e Validators definem e validam os contratos de entrada. Services coordenam as operações e aplicam as regras de negócio. Entities e Data representam o modelo e seu mapeamento no banco.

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

## Regras de negócio

### Rules

Regras reutilizáveis que não dependem de infraestrutura foram isoladas na pasta `Rules`, permitindo reutilização e testes unitários independentes.

---

## Tratamento de erros

Foi implementado um middleware global de tratamento de exceções para centralizar as respostas de erro da API e evitar repetição de código nos controllers.

---

## Modelo financeiro do MVP

### Identidade e origem

Contas e transações têm identidade interna. As referências externas ficam associadas à origem para rastreabilidade e reconciliação. Uma troca de provedor permite vincular os movimentos à mesma conta interna e preservar transações conciliadas, correções e aportes. [Contrato de ingestão](https://github.com/issaahr/household-expense-manager/issues/12) · [Reconciliação](https://github.com/issaahr/household-expense-manager/issues/14)

### Datas

A data da movimentação tem significado financeiro e `CreatedAt` registra a criação do lançamento. No cartão, o histórico pode apresentar a data original da compra e os agregados mensais usam o mês de vencimento da fatura. Cada parcela segue a sua própria fatura. As regras de fechamento estão no [escopo do MVP](project-scope.md).

### Classificação

`CategoryId` guarda o vínculo com a categoria interna. A operação de classificação manual grava `CategoryManuallySet` mesmo quando a categoria é removida. Assim, a ingestão pode distinguir uma escolha explícita de um lançamento que ainda pode receber sugestão. [Revisão de classificações](https://github.com/issaahr/eora/issues/16)

### Valores monetários

Valores financeiros utilizam `decimal` no backend, evitando problemas de precisão comuns ao tipo `double`.

No Livro-caixa, o formulário converte a vírgula do formato brasileiro em ponto e envia o valor como texto decimal. A API usa `decimal` para validar e persistir o valor. A edição e a formatação da tabela usam `amountDecimal` da resposta para preservar os centavos.

### Entrada e sincronização

O lançamento manual e a ingestão compartilham as regras financeiras. O conector bancário e o importador de planilhas traduzem entradas externas para um contrato comum. Autenticação, paginação, eventos e tipos de resposta específicos do Pluggy ficam no conector. [Sincronização com o Pluggy](https://github.com/issaahr/household-expense-manager/issues/13)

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
