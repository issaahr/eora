# Operar o Eora

Execute os comandos a partir da raiz do repositório.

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
| `make test-backend` | Prepara PostgreSQL isolado, aplica migrations, roda a suíte completa e limpa os recursos |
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

Após a primeira inicialização em um banco vazio, [provisione um usuário](../backend/README.md#acesso-individual). Se já houver dados no Livro-caixa, siga o [procedimento de migração](../backend/README.md#banco-com-livro-caixa-existente) antes de iniciar a API atualizada.

Serviços disponíveis:

| Serviço | Endereço |
| --- | --- |
| Frontend | http://localhost:5173 |
| API | http://localhost:8080 |
| Swagger | http://localhost:8080/swagger |
| Health Check | http://localhost:8080/health |

### Testar o backend com PostgreSQL isolado

Instale GNU Make e o SDK .NET compatível com `global.json` e mantenha o Docker em
execução com contêineres Linux. No Windows e no Linux, execute na raiz:

```bash
make test-backend
```

O alvo usa um executor C# para coordenar preparação, testes e limpeza nos dois sistemas.
Ele cria um PostgreSQL 16 exclusivo por execução, com porta aleatória em loopback e
credenciais geradas em memória. Não lê os arquivos `.env` da instalação nem usa seus
serviços, banco ou volumes. Execuções simultâneas recebem bancos distintos.

O executor aguarda o banco, aplica as migrations pelo comando `--migrate` da API e
roda `dotnet test` em Release. Não é necessário instalar `dotnet-ef` nem preparar
manualmente variáveis de conexão. Os testes de reconciliação e os demais testes de
ingestão que aceitam PostgreSQL recebem a mesma conexão descartável.

O TRX é conferido antes da aprovação: todos os resultados precisam estar aprovados,
nenhum teste pode ser ignorado e os cenários bancários de reconciliação precisam ter
sido executados. A saída informa os totais da suíte e da reconciliação, sem fixar uma
quantidade que impediria novos testes. Sem configurar a conexão específica, chamar
`dotnet test` diretamente ainda pode ignorar os testes relacionais.

O contêiner, seus volumes anônimos, as chaves de teste e o relatório temporário são
removidos também em falhas de migration, falhas de teste e cancelamento capturável
com Ctrl+C. A limpeza usa somente o identificador daquela execução. A imagem compartilhada
do PostgreSQL e os caches usuais de compilação e NuGet permanecem disponíveis para
as próximas chamadas. A primeira preparação pode baixar a imagem e dependências.

Se a limpeza falhar, o comando retorna falha e identifica o recurso pendente.
Encerramento forçado do processo ou desligamento abrupto podem impedir a limpeza;
nessa situação, o nome começa com `eora-test-backend-` e o rótulo
`eora.test-backend.run` identifica a execução. Confira esse identificador antes de
remover qualquer recurso manualmente.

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

A instalação antiga que usava o volume `eora_private-tls` pode executar `make private`
diretamente após instalar o mkcert. O volume antigo deixa de ser usado; nenhum volume
ou certificado antigo é removido automaticamente. A preparação do TLS local fica nos
alvos `make tls-local`, `make tls-renew` e `make private`.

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
e o encaminhamento do proxy conforme a [configuração de segurança da API](../backend/README.md).

Para publicar frontend e API em origens diferentes, passe a origem HTTPS da API ao build
do frontend com `--build-arg VITE_API_URL=https://api.example.com` e autorize a origem
exata do frontend na API com `Security__Production__AllowedOrigins__0=https://app.example.com` na configuração da implantação.
Os cookies de sessão e CSRF usam `SameSite=Lax`. Subdomínios HTTPS do mesmo domínio
registrável atendem a essa configuração. Domínios registráveis distintos exigem uma
decisão sobre o fluxo de autenticação antes da publicação.
