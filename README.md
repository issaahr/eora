# Household Expense Manager

Gerenciador privado de finanças pessoais, em desenvolvimento a partir da base de um desafio técnico.

## Stack

<p align="center">
  <img src="https://img.shields.io/badge/.NET%2010-512BD4?logo=dotnet&logoColor=white" />
  <img src="https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white" />
  <img src="https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white" />
  <img src="https://img.shields.io/badge/React-61DAFB?logo=react&logoColor=black" />
  <img src="https://img.shields.io/badge/TypeScript-3178C6?logo=typescript&logoColor=white" />
  <img src="https://img.shields.io/badge/Docker-2496ED?logo=docker&logoColor=white" />
</p>

## Sobre

O MVP reúne várias contas de uma pessoa em um histórico financeiro. O escopo inclui sincronização bancária pelo Meu Pluggy, importação de planilha e lançamento manual, com classificação de gastos, limites mensais por categoria e metas de economia.

As entregas e os critérios de aceite são acompanhados no [GitHub Project](https://github.com/users/issaahr/projects/4).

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

Crie os arquivos de ambiente locais a partir dos modelos. O Compose publica os serviços apenas em loopback e cada serviço lê seu próprio arquivo.

```bash
cp env/frontend/.env.example env/frontend/.env
cp env/backend/.env.example env/backend/.env
cp env/backend/postgres/.env.example env/backend/postgres/.env
```

Preencha `POSTGRES_PASSWORD` em `env/backend/postgres/.env` e `ConnectionStrings__DefaultConnection` em `env/backend/.env`. Na conexão da API, use o host `postgres` e os mesmos banco, usuário e senha configurados para o PostgreSQL. O arquivo `env/frontend/.env` contém a URL pública da API. Se você já usava um `.env` na raiz, copie os valores existentes para os arquivos correspondentes antes de subir o Compose.

Suba a aplicação:

```bash
docker compose up --build
```

Após a primeira inicialização em um banco vazio, [provisione um usuário](./backend/README.md#acesso-individual). Se já houver dados no Livro-caixa, siga o [procedimento de migração](./backend/README.md#banco-com-livro-caixa-existente) antes de iniciar a API atualizada.

Serviços disponíveis:

| Serviço | Endereço |
| --- | --- |
| Frontend | http://localhost:5173 |
| API | http://localhost:8080 |
| Swagger | http://localhost:8080/swagger |
| Health Check | http://localhost:8080/health |

## Executando manualmente

Consulte os guias específicos:

- [Backend](./backend/README.md)
- [Frontend](./frontend/README.md)

## Documentação

- [Decisões técnicas](./docs/technical-decisions.md)
- [Escopo do MVP](./docs/project-scope.md)
- [Contrato interno de ingestão](./docs/ingestion-contract.md)
- [Instruções de desenvolvimento](./AGENTS.md)

## Integração contínua

O [workflow de CI](./.github/workflows/ci.yml) roda em pull requests para `main` e em pushes na `main`. O job **Frontend** instala as dependências pelo lockfile, roda lint e testes e gera o build. O job **Backend** usa o SDK do `global.json` para rodar a suíte em `Release`.

## Licença

Este projeto está disponível sob a licença MIT.
