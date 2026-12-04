# Perfis de conexão bancária

Defina `BankConnections__Profile` no ambiente da API. Cada pessoa conserva seu espaço. A mesma instalação pode ter várias instituições. A sessão informa ao frontend quais ações apresentar em **Importar**.

| Perfil | Uso e configuração |
| --- | --- |
| Disabled | Padrão sem configuração. Livro-caixa, lançamentos manuais e planilhas continuam disponíveis. |
| Demo | Simulador com banco de dados, volumes, usuários e configuração próprios. Usa as duas ações de simulação em Importar. |
| PluggySandbox | Credenciais de aplicação Sandbox, segredo de webhook e IDs permitidos. Fluxo básico e Open Finance fictício podem coexistir. |
| MeuPluggy | Aplicação pessoal, `Pluggy__ClientId`, `Pluggy__ClientSecret` e vínculo administrativo com o espaço pessoal. O segredo de webhook é opcional para leitura local. |
| Pluggy | Widget limitado aos conectores liberados pela aplicação e pela configuração da instalação privada. |

## Preparar a instalação

1. Defina o perfil e as opções correspondentes na API. No Compose de desenvolvimento, a API aplica as migrations ao iniciar. Valide o Compose com `docker compose config --quiet`.
2. Confira `/health`, entre em **Importar** e confirme as ações da tabela. Se reutilizar um banco com origens anteriores, confira o diagnóstico abaixo antes de reconectar.
3. Para o portfólio, use `Demo`, banco e volumes dedicados e usuários fictícios. O [README do backend](../backend/README.md#publicação-e-pluggy-sandbox) descreve a publicação.

Se o widget pedir confirmação no aplicativo do banco, conclua a autorização lá e volte a **Importar → Concluir conexão**. O Eora consulta o estado do item no servidor. Na reconexão, o widget solicita credenciais conforme a exigência da instituição. [Renovação pelo widget](https://docs.pluggy.ai/en/docs/connect-widget/updating-item)

### Habilitar conectores regulares adicionais

No perfil `Pluggy`, selecione no Dashboard os bancos que o widget deve oferecer. A seleção é da equipe Pluggy. Configure a URI de retorno HTTPS ao oferecer Open Finance. Sem listas locais, a API aceita itens autorizados dessa aplicação com canal regular identificado pelo provedor e exige retorno configurado para Open Finance. O filtro visual do Dashboard e as verificações do servidor têm funções distintas.

Para restringir também no servidor, configure `Pluggy__OpenFinanceConnectorIds__N` e/ou `Pluggy__RegularConnectorIds__N`. A partir do primeiro ID configurado, somente os IDs das listas são aceitos no respectivo canal. Numere cada lista a partir de zero. Sandbox e conector pessoal continuam em seus perfis próprios. [Configuração no Dashboard](https://docs.pluggy.ai/pt/docs/guides/dashboard-connectors)

## Autorizar e renovar no Meu Pluggy

Depois de aplicar as migrations e provisionar um usuário, o operador associa o espaço uma vez. Exemplo com login fictício:

```sh
docker compose exec backend dotnet Eora.Api.dll --assign-personal-workspace ana-teste
```

Ao atualizar uma instalação existente, execute o comando para o titular anterior antes de retomar as leituras. Até a associação, login e Livro-caixa continuam disponíveis e as leituras pessoais ficam bloqueadas. O comando confere o login legado em `Pluggy__OwnerUsername`, se presente, e o espaço de todas as origens pessoais existentes. Repetir para o mesmo espaço preserva o vínculo. Uma tentativa de transferi-lo para outro espaço é recusada. Após a associação, o operador pode remover a variável legada.

Para o aceite da HEM-11, o titular pode seguir o [roteiro opcional de conferência da conta e do cartão em duas leituras](hem11-conferencia-conta-cartao.md).

1. No Meu Pluggy, entre na sua conta, conecte um banco e faça o consentimento com a instituição. Repita para o segundo banco. A oferta pessoal consultada permite até cinco conexões. O limite pertence ao provedor. [Guia oficial](https://meu.pluggy.ai/api-guide)
2. No Dashboard da Pluggy, abra **Aplicações → sua aplicação → Demo → Conectar conta**. Se tiver personalizado os conectores, habilite **MeuPluggy** no grupo pessoal de conectores diretos. Escolha **MeuPluggy**, entre e autorize o compartilhamento do primeiro banco com essa aplicação. Repita para o segundo banco.
3. Em **Itens conectados**, abra cada item e copie seu ID em privado. No Eora, entre com o login associado ao espaço, abra **Importar → Conectar banco** e cole o ID correspondente. Se solicitado, confirme o código COMPE de três dígitos do banco. O servidor consulta o item conhecido e suas contas. A informação do titular fica distinguível da evidência devolvida pela conta. [Dados da conta e COMPE](https://docs.pluggy.ai/en/docs/products/accounts)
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

Se uma leitura posterior devolver o ID original e o substituto para a mesma referência, inclusive em páginas diferentes, a origem volta para conferência em **Reconectar**. A releitura do lote responde com conflito e preserva o conteúdo já registrado. Retome depois de conferir os IDs com o provedor.

## Diagnóstico de duplicatas e conferência de cartão

Execute o [SQL de diagnóstico](diagnose-bank-overlap.sql) com acesso somente de leitura. Ele separa referências externas exatas e candidatos por campos financeiros, compara a última observação e conserva a multiplicidade. Os totais por estado e o total entre estados permitem identificar os exclusivos. Coincidências servem para conferência humana. A consulta pareia origens pelo espaço e pelo conector. No Meu Pluggy, o mesmo intermediário pode atender bancos distintos. Confira a identidade antes de interpretar o par como duplicata. Os exclusivos de cada lado precisam ser conferidos antes de qualquer reconciliação.

Para interromper leituras imediatamente antes da migração, o operador pode usar `docker compose stop backend`. Após migrar, reconecte somente a origem escolhida. A duplicata antiga fica suspensa. Separe os exclusivos e confira os candidatos e as decisões manuais antes de autorizar qualquer reconciliação do histórico. Trocar o vínculo ativo não elimina os lançamentos que já entraram no consolidado.

No perfil Sandbox, `docker compose exec backend dotnet Eora.Api.dll --audit-sandbox-cards` consulta itens permitidos e imprime contagens de campos e tratamentos dos movimentos em revisão. Para atualizar um lote, use **Reprocessar lote** na origem identificada. O fluxo de revisão e os exemplos HTTP estão no [contrato de ingestão](ingestion-contract.md#natureza-do-cartão-e-releitura).
