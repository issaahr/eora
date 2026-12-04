# Eora

Gerenciador privado de finanças pessoais.

A instalação escolhe como oferecer conexões bancárias em Importar. Para configurar a demonstração pública, o Sandbox, o Meu Pluggy pessoal ou a integração regular, consulte o [guia de perfis e migração](docs/bank-connections.md).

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

O Eora reúne contas e cartões em um Livro-caixa privado. Cada usuário tem seu próprio espaço.
O aplicativo oferece lançamentos manuais, importação de CSV e Excel, revisão de duplicatas e
classificação de despesas. O Resumo mostra os totais do mês, os limites por categoria e o
progresso das metas. Compras de cartão entram nos totais pelo mês de vencimento da fatura confirmada.

As entregas e os critérios de aceite são acompanhados no [GitHub Project](https://github.com/users/issaahr/projects/4).

## Demonstração

Em uma instalação com o modo demo habilitado e um usuário fictício, abra **Importar**:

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

Crie os arquivos de ambiente locais a partir dos modelos. O Compose publica os serviços apenas em loopback e cada serviço lê seu próprio arquivo.

```bash
cp env/frontend/.env.example env/frontend/.env
cp env/backend/.env.example env/backend/.env
cp env/backend/postgres/.env.example env/backend/postgres/.env
```

Preencha `POSTGRES_PASSWORD` em `env/backend/postgres/.env` e `ConnectionStrings__DefaultConnection` em `env/backend/.env`. Na conexão da API, use o host `postgres` e a porta interna `5432`, com o mesmo banco, usuário e senha configurados para o PostgreSQL. O arquivo `env/frontend/.env` contém a URL pública da API.

Se você já tem `env/backend/.env`, inclua `ASPNETCORE_ENVIRONMENT=Development` para rodar a API localmente. Se usava `EORA_FRONTEND_ORIGIN`, transfira a origem para `Security__AllowedOrigins__0` no arquivo da API.

O `.env` da raiz é opcional e pode definir `EORA_FRONTEND_PORT`, `EORA_API_PORT` e `EORA_POSTGRES_PORT` para mudar as portas publicadas no host. Se trocar a porta do frontend, ajuste as origens `Security__AllowedOrigins__0` e `Security__AllowedOrigins__1` em `env/backend/.env`. Se trocar a porta pública da API, atualize `VITE_API_URL` em `env/frontend/.env`.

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

### Uso privado com HTTPS no Windows

Na instalação privada, o Compose publica apenas [https://localhost:8443](https://localhost:8443).
O Caddy serve o frontend compilado e encaminha a API em Production. O projeto `eora`
reutiliza os volumes existentes do PostgreSQL e das chaves de sessão. Antes de atualizar
um banco existente, faça backup e aplique as migrations da versão com `dotnet ef database update`.

Na raiz do checkout, com PowerShell 7.4 ou posterior, inicialize o certificado local e
ative o override. O primeiro comando gera um certificado de servidor para `localhost`
com validade de um ano, guarda a chave em um volume privado do Docker e adiciona o
certificado público ao repositório de confiança do usuário Windows. O volume externo
`eora_private-tls` acompanha o projeto `eora`. A rede do proxy usa `172.29.83.0/28`.

```powershell
./scripts/private-local/Initialize-LocalTls.ps1
Copy-Item -LiteralPath docker-compose.private.yml -Destination docker-compose.override.yml
docker compose -p eora config --quiet
docker compose -p eora up -d --build
```

O Compose carrega essa cópia local automaticamente nas próximas inicializações. Se atualizar
o arquivo privado do repositório, atualize também a cópia. Para repetir o aceite com Node 24,
execute `node --use-system-ca scripts/hem11-local/verify.mjs --private-local`. Cada execução
cria duas identidades e dois lançamentos fictícios no banco da instalação.

Para publicar frontend e API em origens diferentes, passe a origem HTTPS da API ao build
do frontend com `--build-arg VITE_API_URL=https://api.example.com` e autorize a origem
exata do frontend na API com `Security__AllowedOrigins__0=https://app.example.com`.
Os cookies de sessão e CSRF usam `SameSite=Lax`. Subdomínios HTTPS do mesmo domínio
registrável atendem a essa configuração. Domínios registráveis distintos exigem uma
decisão sobre o fluxo de autenticação antes da publicação.

## Executando manualmente

Consulte os guias específicos:

- [Backend](./backend/README.md)
- [Frontend](./frontend/README.md)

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
