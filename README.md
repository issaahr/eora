# Eora

Uma compra de outubro pode aparecer no extrato e na planilha, com a fatura prevista para novembro. Como conferir em que mês ela pesa no orçamento e evitar contá-la duas vezes?

O Eora reúne contas e cartões em um Livro-caixa privado. Você pode vincular uma importação a um lançamento existente, revisar o mês da fatura e conferir o efeito no Resumo. Cada usuário acompanha suas despesas, limites e metas no próprio espaço.

![Resumo da demonstração com a movimentação de novembro e o progresso da meta de viagem](docs/demo-resumo.png)

## Experimentar a interface no navegador

A demonstração usa dados fictícios e funciona apenas com o frontend. Com Node.js 24, inicie o frontend a partir da raiz do repositório.

```bash
cd frontend
npm ci
npm run dev
```

Abra o [Resumo da demo local](http://localhost:5173/demo/summary). Em **Importar**, escolha **Simular importação** para registrar uma compra de ração de R$ 89,00. Em **Ver resumo do mês**, a movimentação líquida passa de R$ 3.713,50 para R$ 3.624,50. Abra **Ver Livro-caixa do mês** para localizar a compra de 24/11. Recarregar a página reinicia o cenário. Para acompanhar a conciliação e a confirmação de faturas no banco de dados, siga o [roteiro com a API](#testar-a-sincronização-com-a-api).

## Decisões de implementação

Acompanhe uma compra de R$ 81,24 desde a leitura do cartão até a revisão da fatura, com os valores esperados e os testes que os verificam. [Como uma compra importada chega ao saldo](docs/compra-ao-saldo.md)

- Planilhas e conexões bancárias geram lançamentos no mesmo modelo usado pelas entradas manuais. As referências externas permitem reconhecer uma nova leitura da mesma compra. [Identidade e origem](docs/technical-decisions.md#identidade-e-origem)
- O Livro-caixa preserva a data da compra e acompanha a previsão, a revisão e a confirmação do mês da fatura. [Cobranças de cartão e mês do consolidado](docs/ingestion-contract.md#cobranças-de-cartão-e-mês-do-consolidado)
- Uma nova observação pode substituir uma revisão de duplicata pendente. A decisão antiga é rejeitada e o lote indica onde está a revisão atual. [Teste de revisão substituída](backend/tests/Eora.Api.Tests/ImportReconciliationTests.DuplicateReviews.cs)

## Stack

<p align="center">
  <img src="https://img.shields.io/badge/.NET%2010-512BD4?logo=dotnet&logoColor=white" />
  <img src="https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white" />
  <img src="https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white" />
  <img src="https://img.shields.io/badge/React-61DAFB?logo=react&logoColor=black" />
  <img src="https://img.shields.io/badge/TypeScript-3178C6?logo=typescript&logoColor=white" />
  <img src="https://img.shields.io/badge/Docker-2496ED?logo=docker&logoColor=white" />
</p>

As entregas e os critérios de aceite são acompanhados no [GitHub Project](https://github.com/users/issaahr/projects/4).

## Testar a sincronização com a API

Prepare uma instalação isolada com API, PostgreSQL, volumes próprios e um usuário fictício. Configure `BankConnections__Profile=Demo` no ambiente da API, entre com esse usuário e abra **Importar**. [Configuração dos perfis](docs/bank-connections.md)

1. Execute **Simular primeira sincronização** para conferir as contas, a despesa do mês e uma parcela provisória.
2. Execute **Simular atualização** para conferir a confirmação da parcela, a conciliação do pagamento e a revisão das mudanças da origem.
3. Adicione um lançamento manual e importe uma planilha do mesmo mês. Confira os totais no **Livro-caixa** e no **Resumo**.

O simulador roda com dados fictícios e sem credenciais do Pluggy. Para conectar e reconectar
um banco fictício em **Importar**, siga o [guia do Pluggy Sandbox](./docs/pluggy-sandbox.md).
A homologação com uma conta e um cartão reais é acompanhada na [HEM-11](https://github.com/issaahr/eora/issues/11).

## Estrutura

```text
.
├── backend/      API ASP.NET Core
├── frontend/     Aplicação React
├── docs/         Documentação do projeto
├── env/          Modelos de ambiente por serviço
└── docker-compose.yml
```

## Executando com Docker

Com Docker Compose e GNU Make 4.3 ou posterior, prepare os arquivos de ambiente de cada serviço. Em uma base existente, confira a migração antes da primeira subida. [Preparar o ambiente](docs/operacao.md#executando-com-docker) · [Migrar um Livro-caixa existente](backend/README.md#banco-com-livro-caixa-existente)

```bash
make normal
```

Acesse o [frontend local](http://localhost:5173) ou o [Swagger da API](http://localhost:8080/swagger). Para entrar no espaço pessoal de uma instalação nova, [crie o primeiro usuário](backend/README.md#acesso-individual).

- [Consultar atalhos do Make e comandos equivalentes do Compose](docs/operacao.md#atalhos-com-gnu-make-no-windows-e-no-linux)
- [Configurar HTTPS privado e renovar certificados](docs/operacao.md#uso-privado-com-https-no-windows-e-no-linux)
- [Publicar com HTTPS no Render](docs/operacao.md#https-no-render)

## Executando manualmente

Consulte os guias específicos:

- [Backend](./backend/README.md)
- [Frontend](./frontend/README.md)

## Testar o backend

Com GNU Make, Docker em execução com contêineres Linux e o SDK .NET compatível com
`global.json`, execute na raiz:

```bash
make test-backend
```

O comando cria um PostgreSQL descartável, aplica as migrations, executa toda a suíte
em Release e recusa testes ignorados. Ao terminar ou receber Ctrl+C, remove os recursos
temporários. [Preparação, resultados e limpeza](docs/operacao.md#testar-o-backend-com-postgresql-isolado)

## Documentação

- [Decisões técnicas](./docs/technical-decisions.md)
- [Escopo do MVP](./docs/project-scope.md)
- [Validação local de HTTPS e isolamento com dados fictícios](./docs/hem11-local-security.md)
- [Contrato interno de ingestão](./docs/ingestion-contract.md)
- [Formato e roteiro da importação de planilha](./docs/spreadsheet-import.md)
- [Instruções de desenvolvimento](./AGENTS.md)

## Integração contínua

O workflow roda em pull requests para `main` e em pushes na `main`. O job **Frontend** instala
as dependências pelo lockfile, roda lint e testes e gera o build. O job **Backend** usa o SDK do
`global.json`, aplica as migrations em PostgreSQL 16 e roda a suíte em `Release`. [Workflow de CI](./.github/workflows/ci.yml)

## Licença

Este projeto está disponível sob a licença MIT.
