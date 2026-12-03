# Instruções de desenvolvimento

- Leia a issue da entrega e o [escopo do MVP](docs/project-scope.md) antes de alterar regras de negócio. Consulte as [decisões técnicas](docs/technical-decisions.md) ao mudar o modelo, a persistência ou a ingestão.
- Confira o estado do Git antes de editar e preserve alterações locais fora da entrega. Dê preferência a mudanças pequenas que possam ser verificadas pela API ou pela interface.
- Use o mesmo modelo financeiro para lançamentos manuais e importados. Mantenha clientes HTTP, tipos de resposta e lógica de sincronização do Pluggy no conector. Use identificadores internos no domínio e guarde referências externas para rastreabilidade e reconciliação.
- Use dados fictícios em testes, seeds e demonstrações. Mantenha credenciais e dados financeiros reais fora do Git, das issues e dos logs.
- Mantenha a [demonstração pública](backend/README.md#publicação-e-pluggy-sandbox) isolada da homologação Pluggy. Habilite o simulador na demo e use apenas itens Sandbox em homologação. A prova com Meu Pluggy pessoal é local e depende do titular.
- Use commits semânticos em inglês, com o ID da tarefa entre parênteses, como `feat(HEM-03): add manual expense editing`.

## Credenciais e configuração

- Mantenha senhas, tokens, chaves e strings de conexão com credenciais fora dos arquivos versionados, inclusive das configurações locais, fixtures e exemplos. Em arquivos `.env.example`, liste os nomes das variáveis sensíveis com valores vazios. Gere os valores fictícios dos testes no ambiente de execução.
- No Docker Compose, use um `env_file` próprio para cada serviço, apontando para arquivos locais ignorados em `env/`. O frontend recebe apenas configuração pública. Os arquivos da API e do PostgreSQL são separados, e cada um recebe apenas os dados necessários. Use o gerenciador de segredos no ambiente de uso.
- Ao alterar Compose ou arquivos de ambiente, confira com `git check-ignore -v` se os arquivos locais de credenciais continuam ignorados e com `git ls-files` se estão fora do índice. Revise o diff preparado para o commit antes do push e use `docker compose config --quiet` para validar a configuração sem imprimir os valores resolvidos.
- Se o scanner sinalizar um segredo, confira o arquivo e o commit apontados antes de alterar a configuração. Corrija a origem do alerta e verifique o resultado do scanner no commit atualizado.

## Comentários e revisão

- Escreva em português os comentários de manutenção e documentação XML. Explique a razão de invariantes e decisões que não sejam evidentes na leitura do código.
- No resumo do PR, indique o cenário fictício executado, a suíte usada e os critérios que dependem do titular. Use o template de PR.

## Backend

- Mantenha em controllers o tratamento HTTP, em validators a validação da entrada, em services as regras financeiras e em EF Core a persistência.
- O cliente externo traduz falhas do provedor. A persistência identifica conflitos de gravação conhecidos. O middleware de exceções devolve o ProblemDetails. Filtros de rota mantêm a validação de segurança antes da ação. Consulte o [middleware](backend/src/Middlewares/ExceptionMiddleware.cs) e o [cliente Pluggy](backend/src/Adapters/Pluggy/PluggyClient.cs).
- Modele conjuntos fechados de negócio com enums e centralize valores fixos das regras em constantes nomeadas. Reaproveite as definições existentes e converta valores específicos de fornecedores nos adaptadores.
- Converta direções, operações, estados e tipos recebidos como texto na fronteira do adaptador, antes de tomar decisões de negócio. Reutilize o enum do domínio quando o significado for equivalente e use um enum do adaptador para conceitos do fornecedor. Mantenha a grafia do protocolo no parser e nas fixtures que reproduzem o payload. Trate valores desconhecidos separadamente dos ausentes quando produzirem resultados diferentes.
- Use o [parser Pluggy](backend/src/Adapters/Pluggy/PluggyWireValues.cs) como exemplo de literal do protocolo na fronteira e o [contrato de status](backend/src/Adapters/Pluggy/PluggyEndpoints.cs) como exemplo de estado tipado.
- Ao alterar um contrato, alinhe DTOs, validação da API, schema do formulário e restrições do banco. Declare no Swagger os códigos de resposta que o endpoint realmente retorna.
- Documente métodos públicos de controllers e serviços com comentários XML. Use `<summary>`, `<param>` e `<returns>` conforme o contrato. Quando a interface do próprio projeto já documentar o contrato, use `<inheritdoc />` na implementação.
- Ao adicionar ou alterar um fluxo público da API, documente o contrato no Swagger e mantenha um exemplo reproduzível com dados fictícios no README do backend.

## Frontend

- Centralize chamadas HTTP em services e coordene carregamento e ações nos hooks. Na interface, apresente estados distintos para carregamento, resultado vazio e erro.
- Ao tratar erros de API no Livro-caixa ou em Importar, reutilize `readApiFailure`. Preserve nos hooks a decisão de recarregar e nas páginas a apresentação e o foco.
- Use Zod para dar feedback imediato no formulário. A API aplica a validação definitiva.
- Mantenha os tipos de requisição e resposta em `frontend/src/types`. A página coordena o fluxo, os formulários cuidam dos próprios campos e validações, e a tabela recebe dados e ações por props.
- Use uniões de tipos para estados e códigos fechados da API. Ao exibir um código recebido, trate valores desconhecidos com uma mensagem genérica e exija um código conhecido quando ele determinar uma ação.
- Use paleta, tipografia, variantes e espaçamento do tema MUI. Mantenha o visual provisório até a V0 ser fechada e use os mockups como referência de fluxo nessa etapa.
- Preserve centavos de ponta a ponta. No Livro-caixa, envie o valor como texto decimal, use `amountDecimal` na edição e na exibição, e mantenha `decimal` no backend.

## Verificação

- Antes de concluir alterações em adaptadores, ingestão ou contratos, revise no diff os `switch`, padrões e comparações com literais textuais. Quando um valor de conjunto fechado decidir um comportamento, confira se há um enum ou tipo reutilizável e se a conversão ocorre na fronteira. Cubra valores conhecidos, ausentes e desconhecidos quando eles produzirem resultados diferentes.
- Rode `dotnet test backend/tests/HouseholdExpenseManager.Api.Tests/HouseholdExpenseManager.Api.Tests.csproj` a partir da raiz para verificar o backend.
- Em `frontend/`, rode `npm run lint`, `npm run test:run` e `npm run build`.
- Ao alterar um fluxo que atravessa a interface e a API, verifique o cenário de aceite com dados fictícios. O [README](README.md) explica como subir o ambiente com Docker Compose.
- Ao alterar migrations, restrições ou consultas que dependem do banco, verifique também no PostgreSQL de desenvolvimento. Os testes de serviço com EF Core InMemory cobrem a lógica da aplicação. A validação do comportamento relacional cabe ao PostgreSQL.
- Na entrega, indique os checks executados e qualquer critério de aceite ainda pendente.
