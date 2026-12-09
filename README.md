# Eora

O Eora reúne contas e cartões em um Livro-caixa privado. Cada usuário tem seu próprio espaço.
O aplicativo oferece lançamentos manuais, importação de CSV e Excel, revisão de duplicatas e
classificação de despesas. O Resumo mostra os totais do mês, os limites por categoria e o
progresso das metas. Compras de cartão entram nos totais pelo mês revisado ou pelo vencimento confirmado da fatura.

![Resumo da demonstração com a movimentação de novembro e o progresso da meta de viagem](docs/demo-resumo.png)

## Experimentar a demo local

A demonstração roda no navegador com dados fictícios. Com Node.js 24, inicie o frontend a partir da raiz do repositório.

```bash
cd frontend
npm ci
npm run dev
```

Abra o [Resumo da demo local](http://localhost:5173/demo/summary). Em **Importar**, escolha **Simular importação** para registrar uma compra de ração de R$ 89,00. Em **Ver resumo do mês**, a movimentação líquida passa de R$ 3.713,50 para R$ 3.624,50. Abra **Ver Livro-caixa do mês** para localizar a compra de 24/11. Recarregar a página reinicia o cenário.

## Decisões de implementação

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

## Demonstração

A instalação escolhe como oferecer conexões bancárias em Importar. Para configurar a demonstração pública, o Sandbox, o Meu Pluggy pessoal ou a integração regular, consulte o [guia de perfis e migração](docs/bank-connections.md).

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

Instale GNU Make 4.3 ou posterior e Docker com Compose. No Windows, instale o Make com
`winget install --id ezwinports.make --exact --source winget` e abra outro terminal.
No Ubuntu ou Debian, use `sudo apt-get install make`.
Os comandos abaixo são executados na raiz do checkout.

| Comando | Ação |
| --- | --- |
| `make normal` | Valida o Compose e sobe o modo normal com build |
| `make private` | Valida o Compose, prepara e verifica o TLS local e sobe o modo privado com build |
| `make tls-local` | Instala a CA local, gera o par ausente e verifica o certificado existente |
| `make tls-renew` | Renova o certificado local; aplique depois com `make private` |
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
prepare os arquivos de ambiente e instale o `mkcert`. O próprio `make private` prepara
o certificado de `localhost:8443`. O modo normal não depende do `mkcert`.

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

### Uso privado com HTTPS no Windows e no Linux

Na instalação privada, o Compose publica apenas [https://localhost:8443](https://localhost:8443).
O Caddy serve o frontend compilado e encaminha a API em Production. O projeto `eora`
reutiliza os volumes existentes do PostgreSQL e das chaves de sessão. Antes de atualizar
um banco existente, faça backup. O Compose aguarda o PostgreSQL saudável, aplica as migrations
e inicia a API após a conclusão com sucesso. Em seguida inicia o frontend.

Instale o [mkcert](https://github.com/FiloSottile/mkcert#installation) no host.
No Windows:

```powershell
winget install --id FiloSottile.mkcert --exact --source winget
```

Abra outro terminal após instalar Make ou mkcert e confira `make --version` e
`mkcert -version`. Se o terminal ainda não encontrar os comandos, feche e reabra
também o aplicativo que o hospeda para atualizar o PATH.

No Ubuntu ou Debian:

```bash
sudo apt-get update
sudo apt-get install make mkcert libnss3-tools ca-certificates
```

Em outras distribuições, siga a instalação do mkcert e das ferramentas NSS indicada
na documentação acima. Execute o Make como seu usuário habitual. O `mkcert -install`
pode pedir autorização do Windows ou a senha de sudo no Linux para instalar a CA
nos repositórios de confiança. Não execute todo o `make private` com sudo.

Com Docker em execução e os arquivos de ambiente preenchidos:

```bash
make private
make create-user MODE=private EORA_USERNAME=user
```

Digite uma senha entre 8 e 1024 caracteres no prompt. O comando cria o login e o espaço
pessoal. Entre em https://localhost:8443 com esse usuário. Para adicionar outro usuário,
repita o comando com outro nome.

O `make private` valida o Compose, executa `mkcert -install`, gera os arquivos ausentes
em `env/private-tls/` e confere validade, SAN de `localhost`, CA emissora e correspondência
da chave. Depois faz o build, aguarda o PostgreSQL, aplica migrations, inicia a API e
recria somente o frontend para o Caddy carregar o certificado atual. A verificação usa
`node:22-alpine` no Docker, sem exigir Node ou PowerShell no host. Essa imagem pode
ser baixada na primeira preparação.

A pasta `env/private-tls/` fica fora do Git e é montada somente para leitura no Caddy.
A chave privada da CA permanece no diretório do mkcert do usuário (`mkcert -CAROOT`)
e não é montada nos contêineres. O verificador recebe somente a CA pública. Não copie
nem compartilhe `rootCA-key.pem`. Cada máquina deve preparar sua própria CA.

Nas próximas chamadas, o certificado válido é reutilizado. Se faltar um dos arquivos,
o par é gerado novamente. Um par expirado, inválido ou emitido por outra CA interrompe
a subida antes do build. Para renovar ou trocar a CA local, execute:

```bash
make tls-renew
make private
```

O verificador avisa quando faltam menos de 30 dias para expirar. Feche e reabra o
navegador após a primeira instalação da CA. Se aparecer `ERR_CERT_AUTHORITY_INVALID`,
confira se o mkcert foi executado no mesmo sistema e usuário do navegador, repita
`make tls-local` e reinicie o navegador. No Linux, instale as ferramentas NSS antes
de repetir esse comando para os navegadores que usam esse repositório.

A instalação antiga que usava `Initialize-LocalTls.ps1` e `eora_private-tls` pode executar
`make private` diretamente após instalar o mkcert. O volume antigo deixa de ser usado;
nenhum volume ou certificado antigo é removido automaticamente. O script PowerShell
antigo apenas encaminha para `make tls-local`, inclusive no Windows PowerShell 5.1.

Se as migrations falharem, o Compose bloqueia o início da API. Confira
`make logs MODE=private`, corrija o erro e repita `make private`.
O único endereço autorizado pelo CORS nesse modo é `https://localhost:8443`.
A rede do proxy usa `172.29.83.0/28`.

Para repetir o aceite com Node 24,
execute `node --use-system-ca scripts/hem11-local/verify.mjs --private-local`. Cada execução
cria duas identidades e dois lançamentos fictícios no banco da instalação.

### HTTPS no Render

No Render, o [HTTPS é gerenciado pela plataforma](https://render.com/docs/tls),
inclusive emissão e renovação para `onrender.com` e domínios próprios configurados.
O mkcert e o Compose privado acima servem ao uso local. Não envie os certificados
locais para o Render. Configure na implantação os hosts e as origens públicas exatas
e o encaminhamento do proxy conforme a [configuração de segurança da API](backend/README.md).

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
