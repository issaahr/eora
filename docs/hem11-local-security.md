# Validação de segurança local com dois espaços

Este é o ensaio fictício da [HEM-08](https://github.com/issaahr/eora/issues/8) e da [HEM-09](https://github.com/issaahr/eora/issues/9) que precede a prova pessoal da [HEM-11](https://github.com/issaahr/eora/issues/11). O Caddy serve o frontend compilado e encaminha a API na mesma origem HTTPS. Apenas o proxy publica uma porta, em loopback. A API roda em Production, com o conector desabilitado, e compartilha uma rede interna com PostgreSQL 16.

## Aceite da instalação privada em 3 de dezembro de 2026

No checkout de `02b128e` com o override privado da HEM-08, o projeto Compose
`eora` publicou apenas a porta HTTPS em loopback. O Windows e o Edge validaram o
certificado de servidor de `localhost`. O health check respondeu 200, a API rodou
em Production e o PostgreSQL conservou o identificador do cluster após as migrations.

Com identidades fictícias, a API respondeu 401 sem sessão e o Edge abriu o login ao
acessar o Livro-caixa. Cada usuário viu apenas seu lançamento na interface e seus
totais na API. A edição cruzada retornou 404, a gravação sem CSRF retornou 400 e a
sessão anterior ao logout retornou 401. O cookie de sessão tinha Secure e HttpOnly.

Os dois arquivos privados de ambiente ficaram acessíveis ao titular, ao SYSTEM e aos
administradores. Os três arquivos de ambiente conservaram o conteúdo e ficaram fora
do índice Git. O frontend recebeu apenas configuração pública. O verificador confirmou
a ausência dos marcadores de teste nos logs e a redução dos registros de acesso do
proxy a informações operacionais. Os três serviços usaram retenção de até três
arquivos de 10 MB cada. A suíte passou nos 152 testes de backend com PostgreSQL 16
descartável e nos 53 de frontend. Lint e build passaram.

O [procedimento do Compose privado](../README.md#uso-privado-com-https-no-windows-e-no-linux)
descreve a configuração usada na máquina. Os blocos a seguir reproduzem o ensaio
separado em um projeto descartável.

## Preparar o ensaio

Na raiz do repositório, abra uma sessão dedicada do PowerShell 7.4 ou superior, com Docker Compose e Node 22 ou superior. Execute os blocos na mesma sessão. Cada execução cria um projeto Compose e arquivos por serviço em um diretório temporário exclusivo. A seleção explícita de `--env-file` dispensa a configuração de desenvolvimento do checkout.

```powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$env:EORA_H11_PROJECT = 'eora-hem11-' + [guid]::NewGuid().ToString('N')
$runDir = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) $env:EORA_H11_PROJECT)
$env:EORA_H11_ENV_DIR = Join-Path $runDir.FullName 'env'
foreach ($service in 'postgres', 'api', 'migrate', 'frontend') {
    New-Item -ItemType Directory -Path (Join-Path $env:EORA_H11_ENV_DIR $service) | Out-Null
}
$postgresEnv = Join-Path $env:EORA_H11_ENV_DIR 'postgres/.env'
$apiEnv = Join-Path $env:EORA_H11_ENV_DIR 'api/.env'
$publicEnv = Join-Path $env:EORA_H11_ENV_DIR 'frontend/.env'
$password = [guid]::NewGuid().ToString('N')
@('POSTGRES_USER=eora_test', 'POSTGRES_DB=eora_test', "POSTGRES_PASSWORD=$password") |
    Set-Content -LiteralPath $postgresEnv
"ConnectionStrings__DefaultConnection=Host=postgres;Database=eora_test;Username=eora_test;Password=$password" |
    Set-Content -LiteralPath $apiEnv
Copy-Item -LiteralPath $apiEnv -Destination (Join-Path $env:EORA_H11_ENV_DIR 'migrate/.env')
'# Frontend e API usam a mesma origem.' | Set-Content -LiteralPath $publicEnv
$compose = @('compose', '--env-file', $publicEnv, '-p', $env:EORA_H11_PROJECT, '-f', 'scripts/hem11-local/compose.yml')
docker @compose --profile tools config --quiet
docker @compose up -d --build --wait postgres proxy
```

## Aplicar migrations e verificar

O endereço do proxy na rede interna determina qual encaminhador a API aceita. O contêiner temporário de migrations executa `dotnet ef database update` no banco fictício pela rede interna, como na suíte relacional da CI. A CA pública do proxy vale apenas para o processo de teste.

```powershell
$proxyId = docker @compose ps -q proxy
$privateNetwork = $env:EORA_H11_PROJECT + '_private'
$addressFormat = '{{ (index .NetworkSettings.Networks "' + $privateNetwork + '").IPAddress }}'
$proxyAddress = docker inspect --format $addressFormat $proxyId
"Security__TrustedProxies__0=$proxyAddress" | Add-Content -LiteralPath $apiEnv

docker @compose run --rm --build migrate
docker @compose up -d --build api
$env:NODE_EXTRA_CA_CERTS = Join-Path $runDir.FullName 'root.crt'
docker @compose cp proxy:/data/caddy/pki/authorities/local/root.crt $env:NODE_EXTRA_CA_CERTS
node scripts/hem11-local/verify.mjs
```

O verificador cria dois usuários e uma despesa diferente em cada espaço. Confere contas, Histórico e Resumo, edição entre espaços, cookie de sessão, rejeição de gravação sem CSRF e revogação no logout. Procura marcadores fictícios nos logs dos três serviços.

Para repetir o aceite visual, consulte a porta com `docker @compose port proxy 8443`. Em um perfil de navegador de teste que confie na CA desse ensaio, abra `https://localhost:<porta>/history` e confira o redirecionamento ao login. Provisione cada usuário adicional com `docker @compose exec api dotnet Eora.Api.dll --create-user <usuario-ficticio>` e informe a senha no prompt. Compare as despesas e os totais entre os espaços. Saia em uma aba e volte à outra para conferir a remoção da tela privada.

Registre a revisão, o ambiente e os resultados na HEM-08. A validação das entradas do conector e do isolamento de sincronização e reprocessamento tem critérios próprios nas issues #8 e #9. Para o ambiente de uso, consulte a [configuração de segurança da API](../backend/README.md).

## Encerrar

Execute também em caso de falha. O identificador exclusivo limita a remoção aos contêineres, redes e volumes criados para este ensaio. Depois, remova a pasta temporária desta execução e feche a sessão dedicada.

```powershell
docker @compose --profile tools down --volumes --rmi local
if ($env:EORA_H11_PROJECT -match '^eora-hem11-[a-f0-9]{32}$' -and
    $runDir.FullName -eq (Join-Path ([IO.Path]::GetTempPath()) $env:EORA_H11_PROJECT)) {
    Remove-Item -LiteralPath $runDir.FullName -Recurse -Force
}
```

Após encerrar o ensaio, o titular pode seguir o [roteiro opcional de conferência da conta e do cartão](hem11-conferencia-conta-cartao.md).
