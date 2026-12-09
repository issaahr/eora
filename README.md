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

Na entrada do Compose normal, **Experimentar a demonstração** abre um Resumo com dados fictícios no navegador e **Entrar com minha conta** abre o login pessoal. No Compose privado, a raiz abre o Resumo quando a sessão está válida e o formulário de login quando é preciso entrar. O [guia do frontend](frontend/README.md#entrada-de-demonstração) descreve a simulação e seu reinício.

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

Na primeira instalação, crie apenas os arquivos de ambiente que ainda faltam a partir dos modelos. O Compose publica os serviços apenas em loopback e cada serviço lê seu próprio arquivo.

```bash
cp env/frontend/.env.example env/frontend/.env
cp env/backend/.env.example env/backend/.env
cp env/backend/postgres/.env.example env/backend/postgres/.env
```

Preencha `POSTGRES_PASSWORD` em `env/backend/postgres/.env` e `ConnectionStrings__DefaultConnection` em `env/backend/.env`. Na conexão da API, use o host `postgres` e a porta interna `5432`, com o mesmo banco, usuário e senha configurados para o PostgreSQL. O arquivo `env/frontend/.env` contém a URL pública da API.

Para desenvolvimento, a API usa `ASPNETCORE_ENVIRONMENT=Development` em `env/backend/.env`. Cada modo do Compose define a lista completa de origens permitidas. Arquivos locais existentes podem conservar as antigas entradas `Security__AllowedOrigins__0` e `__1`.

O `.env` da raiz é opcional e pode definir `EORA_FRONTEND_PORT`, `EORA_API_PORT` e `EORA_POSTGRES_PORT` para mudar as portas publicadas no host. As origens HTTP de desenvolvimento para `localhost` e `127.0.0.1` acompanham a porta publicada do frontend. Se trocar a porta pública da API, atualize `VITE_API_URL` em `env/frontend/.env`.

### Atalhos com GNU Make no Windows e no Linux

Instale GNU Make e Docker com Compose. No Windows, instale o Make com
`winget install --id ezwinports.make --exact --source winget` e abra outro terminal.
No Ubuntu ou Debian, use `sudo apt-get install make`.
Os comandos abaixo são executados na raiz do checkout.

| Comando | Ação |
| --- | --- |
| `make normal` | Valida o Compose e sobe o modo normal com build |
| `make private` | Valida o Compose e sobe o modo privado com build |
| `make stop MODE=normal` | Para os serviços do modo normal |
| `make stop MODE=private` | Para os serviços do modo privado |
| `make logs MODE=private` | Acompanha as últimas 100 linhas de log e as novas mensagens |
| `make create-user MODE=private EORA_USERNAME=user` | Solicita a senha e cria o login no backend em execução |

`MODE` aceita `normal` ou `private` e assume `normal` quando omitido nos comandos
`stop`, `logs` e `create-user`. Para acompanhar logs, use Ctrl+C para encerrar a leitura.
`make` sem argumentos mostra os comandos disponíveis.

Os dois modos usam o projeto `eora`. Para trocar de modo, execute o alvo desejado.
O Compose recria os serviços com a configuração escolhida e remove os serviços que
deixaram de fazer parte dela. Os volumes do banco e das chaves de sessão são preservados.
Para outra instalação, informe o mesmo `PROJECT` em todas as chamadas, por exemplo
`make normal PROJECT=eora-teste`.

Cada alvo seleciona os arquivos Compose explicitamente, inclusive quando houver
`COMPOSE_FILE` no ambiente ou um `docker-compose.override.yml` local.
Cada subida executa validação, build de `backend` e `frontend` e depois
`up --no-build`. Se a validação ou o build falhar, o Make interrompe o alvo.
API, frontend e migrations usam imagens locais com `pull_policy: never`.
As migrations reutilizam a imagem da API do mesmo projeto.
PostgreSQL, imagens-base e dependências do build precisam estar disponíveis
localmente ou ser baixados na primeira preparação.
A ordem de inicialização continua definida no Compose. No modo privado, a API
aguarda as migrations concluírem com sucesso.

O alvo `private` usa o Compose privado local descrito abaixo. Na primeira instalação,
prepare os arquivos de ambiente e o certificado TLS antes de chamar `make private`.
A configuração atual usa `localhost:8443` e o certificado do volume `eora_private-tls`.
Um deploy com domínio próprio exige a configuração correspondente de HTTPS, origem
permitida e proxy.

Para subir o modo normal:

```bash
make normal
```

O comando Docker equivalente é:

```bash
docker compose -p eora -f docker-compose.yml build backend frontend
docker compose -p eora -f docker-compose.yml up -d --no-build --remove-orphans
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
um banco existente, faça backup. O Compose aguarda o PostgreSQL saudável, aplica as migrations
e inicia a API após a conclusão com sucesso. Em seguida inicia o frontend.

Na primeira instalação, execute `./scripts/private-local/Initialize-LocalTls.ps1` na raiz
do checkout. Pelo Windows PowerShell 5.1, o script localiza e chama o PowerShell 7.4 ou posterior.
Se precisar instalar esse runtime, execute `winget install --id Microsoft.PowerShell --exact` e abra outro terminal. O comando gera o certificado para
`localhost` com validade de um ano, guarda a chave no volume externo `eora_private-tls` e adiciona o
certificado público ao repositório de confiança do usuário Windows.

Para selecionar o Compose privado nesta sessão do PowerShell e reutilizar o projeto
`eora`, execute:

```powershell
$env:COMPOSE_FILE = 'docker-compose.yml;docker-compose.private.yml'
docker compose -p eora config --quiet
docker compose -p eora build backend frontend
docker compose -p eora up -d --no-build --remove-orphans
```

Depois que o `up` terminar, crie o primeiro login no terminal:

```powershell
docker compose -p eora -f docker-compose.yml -f docker-compose.private.yml exec backend dotnet Eora.Api.dll --create-user user
```

Digite uma senha entre 8 e 1024 caracteres no prompt. O comando cria o login e o espaço
pessoal. Entre em https://localhost:8443 com esse usuário. Para adicionar outro usuário,
repita o comando com outro nome.

Se a etapa de migrations falhar, o Compose bloqueia o início da API. Confira
`docker compose -p eora logs migrations`, corrija o erro e repita o `up`.

Para usar essa seleção nas próximas sessões no Windows, a mesma configuração pode ser
incluída no `.env` da raiz como `COMPOSE_FILE=docker-compose.yml;docker-compose.private.yml`.
A seleção explícita usa o arquivo privado versionado diretamente, inclusive em
instalações que ainda têm a cópia antiga `docker-compose.override.yml`. O único endereço
autorizado pelo CORS nesse modo é `https://localhost:8443`. A rede do proxy usa `172.29.83.0/28`.

Para repetir o aceite com Node 24,
execute `node --use-system-ca scripts/hem11-local/verify.mjs --private-local`. Cada execução
cria duas identidades e dois lançamentos fictícios no banco da instalação.

Para publicar frontend e API em origens diferentes, passe a origem HTTPS da API ao build
do frontend com `--build-arg VITE_API_URL=https://api.example.com` e autorize a origem
exata do frontend na API com `Security__Production__AllowedOrigins__0=https://app.example.com` na configuração da implantação.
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
