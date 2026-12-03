# Perfis de conexão bancária

Defina `BankConnections__Profile` no ambiente da API. Cada pessoa conserva seu espaço. A mesma instalação pode ter várias instituições. A sessão informa ao frontend quais ações apresentar em **Importar**.

| Perfil | Uso e configuração |
| --- | --- |
| Disabled | Padrão sem configuração. Livro-caixa, lançamentos manuais e planilhas continuam disponíveis. |
| Demo | Simulador com banco de dados, volumes, usuários e configuração próprios. Usa as duas ações de simulação em Importar. |
| PluggySandbox | Credenciais de aplicação Sandbox, segredo de webhook e IDs permitidos. Fluxo básico e Open Finance fictício podem coexistir. |
| MeuPluggy | Aplicação pessoal, `Pluggy__ClientId`, `Pluggy__ClientSecret` e `Pluggy__OwnerUsername` com o login local do titular. O segredo de webhook é opcional para leitura local. |
| Pluggy | Widget limitado aos conectores liberados pela aplicação e pela configuração da instalação privada. |

## Migrar uma instalação

| Antes | Depois | Opções a conservar |
| --- | --- | --- |
| Ambas as flags desligadas, inclusive com `Pluggy__Mode=Sandbox` | `BankConnections__Profile=Disabled` | Configuração dos serviços independentes |
| Apenas `Demo__Enabled=true` | `BankConnections__Profile=Demo` | Banco dedicado à demonstração |
| Apenas `Pluggy__Enabled=true`, modo ausente ou Sandbox | `BankConnections__Profile=PluggySandbox` | Credenciais, segredo de webhook, `Pluggy__SandboxConnectorId`, `Pluggy__SandboxConnectorIds__0`, índices seguintes e retorno OAuth quando usado |
| Apenas `Pluggy__Enabled=true` com `Pluggy__Mode=OpenFinance` | `BankConnections__Profile=Pluggy` | Credenciais, segredo, `Pluggy__OpenFinanceConnectorIds__0` e demais IDs, mais `Pluggy__OAuthRedirectUri` HTTPS |

1. Faça backup privado. Antes de migrar um banco com histórico bancário, execute o diagnóstico abaixo. Pare o backend antigo antes da migration para que um worker da versão anterior não continue lendo.
2. Configure o perfil na API, conserve as opções da coluna à direita e remova `Demo__Enabled`, `Pluggy__Enabled` e `Pluggy__Mode`. A compatibilidade legada gera aviso no startup e será removida em versão futura anunciada. Flags ativas conflitantes interrompem a inicialização.
3. Na raiz, com a conexão do banco alvo injetada pelo gerenciador de segredos, aplique `dotnet ef database update --project backend/src`. No Compose de desenvolvimento, a inicialização da API aplica as migrations. Valide com `docker compose config --quiet` e recrie com `docker compose up -d --build backend frontend`.
4. Confira `/health`, entre em **Importar** e confira as ações da tabela. A migration mantém origens sem identidade suspensas. Um vínculo anterior ao widget, sem metadados do conector, foi criado pelo CLI Sandbox. Nas demais origens antigas, o ID e o nome do conector por si sós não comprovam o canal. Reconecte a origem escolhida no perfil correto para que o servidor valide o item antes de agendar leituras.
5. Na publicação do portfólio, crie banco e volumes vazios, use `Demo`, provisione usuários fictícios e simule as duas leituras. Uma troca de perfil preserva o conteúdo do banco pessoal. O procedimento de build, migrations e proxy HTTPS está no [README do backend](../backend/README.md#publicação-e-pluggy-sandbox).

### Habilitar conectores regulares adicionais

Use `Pluggy__OpenFinanceConnectorIds__N` para exigir Open Finance fora do Sandbox e configure a URI de retorno HTTPS. Para um conector direto, habilite-o primeiro na aplicação Pluggy, escolha explicitamente o perfil `Pluggy` e acrescente seu ID em `Pluggy__RegularConnectorIds__N`. Numere cada lista a partir de zero e mantenha os IDs das duas listas distintos. O conector intermediário pessoal tem perfil próprio. [Configuração no Dashboard](https://docs.pluggy.ai/pt/docs/guides/dashboard-connectors)

## Autorizar e renovar no Meu Pluggy

1. No Meu Pluggy, entre na sua conta, conecte um banco e faça o consentimento com a instituição. Repita para o segundo banco. A oferta pessoal consultada permite até cinco conexões. O limite pertence ao provedor. [Guia oficial](https://meu.pluggy.ai/api-guide)
2. No Dashboard da Pluggy, abra **Aplicações → sua aplicação → Demo → Conectar conta**. Se tiver personalizado os conectores, habilite **MeuPluggy** no grupo pessoal de conectores diretos. Escolha **MeuPluggy**, entre e autorize o compartilhamento do primeiro banco com essa aplicação. Repita para o segundo banco.
3. Em **Itens conectados**, abra cada item e copie seu ID em privado. No Eora, entre com o login configurado em `Pluggy__OwnerUsername`, abra **Importar → Conectar banco** e cole o ID correspondente. Se solicitado, confirme o código COMPE de três dígitos do banco. O servidor consulta o item conhecido e suas contas. A informação do titular fica distinguível da evidência devolvida pela conta. [Dados da conta e COMPE](https://docs.pluggy.ai/en/docs/products/accounts)
4. Confira duas origens, cada uma com suas contas e cartões. Repita o primeiro vínculo para verificar a proteção contra duplicidade. Para renovar, faça o novo consentimento no Meu Pluggy, confira no Dashboard qual item agora contém os dados e use **Reconectar** no vínculo daquele banco. O proxy reflete a atualização do original, normalmente diária. A leitura do Eora usa GET. [Renovação e atualização pessoal](https://docs.pluggy.ai/en/docs/guides/meu-pluggy-personal-use)
5. Confira que a origem e as contas internas permanecem iguais e que a revisão de mês sobreviveu. Se IDs antigos e novos não puderem ser conciliados, preserve a origem em revisão e confira as referências com o titular. Mantenha CPF, senha, IDs pessoais e extratos fora de issues e logs.

### Conferir referências alteradas

Se a renovação mudou o ID de uma conta ou de um movimento, o servidor suspende a substituição enquanto houver referências antigas sem correspondência. Confira o item e as contas no Dashboard com o titular. No banco privado, as referências originais da origem estão em `IngestionAccountLinks.ExternalAccountRef` e `IngestionMovementReferences.ExternalMovementRef`, filtradas por espaço e `SourceId`. Na reconexão, abra **Conferir IDs que mudaram na origem** e informe apenas os pares confirmados. Os IDs iguais dispensam mapeamento. O campo aceita esta estrutura com UUIDs fictícios.

```json
[{
  "currentAccount":"aaaa0000-0000-4000-8000-000000000011",
  "originalAccount":"aaaa0000-0000-4000-8000-000000000012",
  "movements":{
    "aaaa0000-0000-4000-8000-000000000013":"aaaa0000-0000-4000-8000-000000000014"
  }
}]
```

A API aceita a mesma lista em `mappings` na conclusão do widget ou na renovação pessoal. Ela verifica a existência dos IDs atuais no item, as referências originais na origem, o tipo de conta, a cobertura e a unicidade. As leituras seguintes usam as referências originais para preservar a conta, o lançamento e a decisão de mês. Movimentos que saíram da janela do provedor conservam suas referências e decisões. Quando IDs desaparecem e outros surgem na mesma conta, o worker suspende a leitura para conferência. Se um ID foi substituído, informe o par em `movements`. Se uma compra antiga A saiu da janela, B permaneceu e C é realmente nova, abra **Reconectar → Conferir IDs que mudaram na origem**. Envie a conta com `"window":{"outsideWindow":["UUID-original-de-A"],"newMovements":["UUID-atual-de-C"]}`. Substitua os exemplos pelos UUIDs conferidos. B dispensa confirmação. O servidor compara as duas listas com a diferença observada nessa conta. Uma mudança durante a conferência exige nova revisão. A e B conservam seus vínculos e C entra pela própria referência. Depois de importar C, o worker lê uma nova compra D automaticamente enquanto apenas A continuar ausente. Se outro movimento desaparecer ao mesmo tempo que surgir um ID novo, a origem volta para conferência.

## Diagnóstico de duplicatas e conferência de cartão

Execute o [SQL de diagnóstico](diagnose-bank-overlap.sql) com acesso somente de leitura. Ele separa referências externas exatas e candidatos por campos financeiros, compara a última observação e conserva a multiplicidade. Os totais por estado e o total entre estados permitem identificar os exclusivos. Coincidências servem para conferência humana.

Para interromper leituras imediatamente antes da migração, o operador pode usar `docker compose stop backend`. Após migrar, reconecte somente a origem escolhida. A duplicata antiga fica suspensa. Separe os exclusivos e confira os candidatos e as decisões manuais antes de autorizar qualquer reconciliação do histórico. Trocar o vínculo ativo não elimina os lançamentos que já entraram no consolidado.

No perfil Sandbox, `docker compose exec backend dotnet HouseholdExpenseManager.Api.dll --audit-sandbox-cards` consulta itens permitidos e imprime contagens de campos e tratamentos dos movimentos em revisão. Para atualizar um lote, use **Reprocessar lote** na origem identificada. O fluxo de revisão e os exemplos HTTP estão no [contrato de ingestão](ingestion-contract.md#natureza-do-cartão-e-releitura).
