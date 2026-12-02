# Pluggy Sandbox no Eora

Este guia cobre a leitura local de um item fictício do Pluggy Bank. O Eora consulta a API da Pluggy por HTTPS e mantém as portas do Compose em loopback. O teste de leitura pode ser feito com a URL do webhook em branco no Dashboard.

## 1. Crie uma aplicação de teste e copie as credenciais

1. No [Dashboard da Pluggy](https://dashboard.pluggy.ai), abra **Applications** e crie ou selecione uma aplicação dedicada ao Sandbox.
2. Na página da aplicação, copie o **Client ID** para `Pluggy__ClientId`.
3. Guarde o **Client Secret** da mesma aplicação em `Pluggy__ClientSecret`. O Dashboard exibe o segredo quando ele é gerado. Se precisar emitir outro, use **Generate new secret** na página da aplicação. [Guia oficial do Dashboard](https://v2.docs.pluggy.ai/pt/docs/guides/dashboard-connectors)
4. Abra **Applications → sua aplicação → Configure → Webhooks** e escolha **Generate signing secret**. Copie o valor completo, incluindo o prefixo `whsec_`, para `Pluggy__WebhookSecret`. O backend exige esse campo para habilitar o Sandbox, inclusive para testar apenas a leitura. [Assinatura dos webhooks](https://docs.pluggy.ai/en/docs/developer-tools/webhook-security)

## 2. Crie um item fictício

1. No Dashboard, abra **Applications → sua aplicação → Demo → Connect Account**.
2. Procure **Sandbox** ou **Pluggy Bank**, escolha **Fluxo básico** e use o usuário fictício de sucesso indicado na documentação do Sandbox. [Fluxo básico](https://docs.pluggy.ai/en/docs/guides/sandbox#1--basic-flows)
3. Aguarde a conclusão da conexão. Em **Connected Items**, abra o item e copie o `itemId`. Guarde esse UUID para o comando de vínculo. [Localização do item no Dashboard](https://v2.docs.pluggy.ai/pt/docs/guides/dashboard-connectors)

## 3. Consulte o ID numérico do conector

O `connector.id` vem da consulta do item. No PowerShell 7, rode o trecho abaixo e forneça os valores nos prompts. O script exibe apenas o ID, o nome e a indicação de Sandbox do conector. A chave temporária é usada em memória. [Autenticação](https://docs.pluggy.ai/en/reference/authentication) · [Consulta de item](https://docs.pluggy.ai/en/reference/items/items-retrieve)

```powershell
$sandboxClientId = Read-Host 'Client ID'
$sandboxClientSecret = Read-Host 'Client Secret' -MaskInput
$sandboxItemId = Read-Host 'UUID do item Sandbox'

try {
    $sandboxAuth = Invoke-RestMethod -Method Post -Uri 'https://api.pluggy.ai/auth' `
        -ContentType 'application/json' `
        -Body (@{ clientId = $sandboxClientId; clientSecret = $sandboxClientSecret } | ConvertTo-Json)

    $sandboxItem = Invoke-RestMethod -Uri "https://api.pluggy.ai/items/$sandboxItemId" `
        -Headers @{ 'X-API-KEY' = $sandboxAuth.apiKey }

    $sandboxItem.connector | Select-Object id, name, isSandbox
} finally {
    Remove-Variable sandboxAuth, sandboxClientSecret, sandboxItem -ErrorAction SilentlyContinue
}
```

Confirme que `isSandbox` é `True` e copie o número de `id` para `Pluggy__SandboxConnectorId`.
O Eora gera sua própria API key a partir do Client ID e do Client Secret quando precisa consultar a Pluggy.

## 4. Configure e recrie o backend

O Compose lê as chaves do backend em `env/backend/.env`. Use o [modelo](../env/backend/.env.example) para consultar os nomes e preserve a conexão do PostgreSQL já configurada. Guarde os valores reais das credenciais apenas na configuração local ignorada pelo Git ou no gerenciador de segredos.

| Variável | Onde obter ou qual valor usar |
| --- | --- |
| `Pluggy__Enabled` | `true` para habilitar o conector local. |
| `Pluggy__ClientId` | Client ID da aplicação Sandbox no Dashboard. |
| `Pluggy__ClientSecret` | Segredo da aplicação Sandbox, exibido na geração. |
| `Pluggy__WebhookSecret` | Segredo de assinatura completo da seção **Webhooks** da mesma aplicação. |
| `Pluggy__SandboxConnectorId` | Inteiro de `connector.id` obtido no passo 3. |
| `Demo__Enabled` | `false` durante o uso do conector. |
| `Swagger__Enabled` | Opcional no Compose local, que já habilita o Swagger em `Development`. Use `true` se quiser habilitá-lo em `Production`. |

Com o Compose já rodando, recrie apenas o backend:

```powershell
docker compose up -d --no-deps --force-recreate backend
```

Na porta padrão, confira HTTP `200` em `http://localhost:8080/health` e procure
`GET /api/pluggy/status` e `POST /api/pluggy/webhook` em `http://localhost:8080/swagger`.
O teste do Swagger confirma o registro das rotas.

## 5. Vincule o item e acompanhe a leitura

Se precisar criar um usuário fictício do Eora, execute o comando abaixo e defina a senha no prompt. Pule esse comando se já tiver um usuário para o teste.

```powershell
docker compose exec backend dotnet HouseholdExpenseManager.Api.dll --create-user ana-teste
```

Use o nome do usuário do **Eora** e o UUID copiado em **Connected Items**:

```powershell
docker compose exec backend dotnet HouseholdExpenseManager.Api.dll --link-pluggy ana-teste ITEM_SANDBOX
```

O comando confere o conector do item, registra o vínculo no espaço do usuário e agenda a leitura. Entre no Eora com esse usuário, abra **Importar → Pluggy Sandbox**, clique em **Atualizar estado** e confira o lote. Repetir o vínculo com o mesmo usuário e item agenda outra leitura.

### Confira compras, pagamentos e ajustes

- **Fluxo básico:** confira uma parcela que traga `billId` e compare o mês no Livro-caixa com o vencimento retornado por `/bills` para o mesmo cartão. Um crédito negativo com os dados de parcela pode ser reconhecido como compra nesse fluxo. Créditos sem evidência suficiente aparecem em revisão.
- **Fluxo Open Finance:** crie um item Sandbox pelo cenário de sucesso do guia da Pluggy, usando apenas o CPF, o login e a senha fictícios publicados no guia. Consulte o `connector.id` desse item. Se diferir do configurado, use uma instalação de teste separada ou ajuste a configuração antes de testar o segundo fluxo. A instalação aceita um ID de conector Sandbox por vez. [Fluxo Open Finance fictício](https://docs.pluggy.ai/en/docs/guides/sandbox#7--open-finance-flow)
- Compare os resultados de **Importar** com as operações da origem. Pagamentos sem evidência de cobertura e ajustes como cashback ficam em revisão e fora das despesas. Cobranças com mês previsto aparecem como **Fatura provisória** até chegar a confirmação. Os dados do Sandbox variam. As regressões no PostgreSQL usam respostas sintéticas para reproduzir os dois perfis e exercitar também a associação e a confirmação posterior da fatura.

A entrega real de eventos é uma etapa separada de homologação. Ela usa uma URL pública HTTPS para `/api/pluggy/webhook` e pode ser conferida pelo HTTP `202` no Dashboard. [Requisitos do webhook](https://docs.pluggy.ai/en/reference/webhooks#url-requirements)
