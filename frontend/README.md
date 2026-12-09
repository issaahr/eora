# Frontend

Aplicação web desenvolvida em React utilizando TypeScript, Vite e Material UI.

<p align="center">
  <img src="https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black" />
  <img src="https://img.shields.io/badge/TypeScript-5.9-3178C6?logo=typescript&logoColor=white" />
  <img src="https://img.shields.io/badge/Vite-8-646CFF?logo=vite&logoColor=white" />
  <img src="https://img.shields.io/badge/Material%20UI-9-007FFF?logo=mui&logoColor=white" />
  <img src="https://img.shields.io/badge/Vitest-4-6E9F18?logo=vitest&logoColor=white" />
</p>

A versão atual abre no Resumo. Use **Nova conta** para cadastrar uma conta manual. Em **Novo lançamento**, selecione **Despesa**, **Receita** ou **Transferência** e confira os totais no histórico do mês. **Editar** abre o lançamento para alteração. Em um lançamento manual, **Excluir** pede confirmação. Em um lançamento importado, **Riscar** retira o valor dos totais e preserva o vínculo com a origem. **Restaurar** devolve o lançamento ao histórico ativo e aos totais para os quais ele é elegível. As rotas antigas de Pessoas, Transações e Sumário redirecionam para o Livro-caixa.

## Estrutura

```text
frontend
├── src
│   ├── components
│   ├── hooks
│   ├── layout
│   ├── pages
│   ├── schemas
│   ├── services
│   ├── tests
│   ├── types
│   └── utils
└── public
```

## Organização

O projeto segue uma organização baseada em componentes e separação de responsabilidades.

- Components contém componentes reutilizáveis e componentes específicos de domínio.
- Hooks centralizam lógica de estado e operações relacionadas aos recursos.
- Services são responsáveis pela comunicação com a API.
- Schemas contêm validações utilizando Zod.
- Types definem contratos TypeScript utilizados pela aplicação.
- Pages representam as telas principais da aplicação.
- Layout contém estruturas compartilhadas de composição da interface.
- Utils contém funções auxiliares reutilizáveis.

A revisão dos itens de importação separa mensagens e estados, decisões de operação,
alterações da origem, revisão de fatura e possíveis duplicatas em componentes próprios.
`ImportBatchItems` compõe a lista; `ImportsPage` mantém a apresentação e o foco, e
`useImports` coordena as ações e o recarregamento por meio do service.

As páginas são carregadas sob demanda pelas rotas. `PageContent` apresenta o estado de
carregamento e permite recarregar após uma falha ao abrir a tela. Nas páginas autenticadas,
o cabeçalho e a navegação permanecem disponíveis enquanto o conteúdo carrega. O build
privado exclui as rotas e os arquivos da demonstração.

## Identidade visual Eora

Os tokens de cor, tipografia, espaçamento e dimensões compartilhadas estão em [eoraTokens.ts](src/theme/eoraTokens.ts). O [tema MUI](src/theme.ts) aplica esses valores à paleta, à tipografia e aos componentes. Use papéis da paleta como `text.secondary` e `background.paper`, o espaçamento do tema e a variante `amount` para valores monetários.

A identidade usa EB Garamond no texto, Pirata One nos títulos e na marca e Courier Prime nos valores. As fontes são carregadas no HTML com alternativas locais definidas nos tokens. A marca do cabeçalho herda as cores do tema. O favicon é o SVG estático da V0.

A navegação aparece na barra superior a partir de 720 px e fica fixa na parte inferior em telas menores. O layout usa os mesmos links nos dois tamanhos, indica a página ativa com `aria-current` e reserva espaço para a barra e a área segura do dispositivo. Acrescente os links em [AppLayout.tsx](src/layout/AppLayout.tsx) à medida que os fluxos ficarem disponíveis.

As páginas autenticadas compartilham o mesmo contêiner de até 1600 px, as margens responsivas e a posição da navegação. Livro-caixa, Importar, Metas e Limites usam o cabeçalho de página compartilhado. No Livro-caixa, **Novo lançamento** fica no cabeçalho e o seletor de mês abre pelo controle de período. Os filtros de conta, tipo e categoria ficam na lateral do desktop e no painel **Filtros** do celular. Molduras usam os mesmos tokens nos painéis, filtros, lista e totais.

O Livro-caixa mostra uma tabela a partir de 720 px e uma lista abaixo desse ponto. As duas apresentações usam os mesmos filtros de mês, conta, tipo e categoria. **Sem categoria** mostra apenas lançamentos sem classificação. Alterar um filtro volta à primeira página. Os totais incluem todas as páginas do resultado filtrado. A movimentação líquida por conta considera as transferências que entram ou saem da conta.

Use **Nova categoria** para ampliar o catálogo. Na tabela ou lista, selecione a categoria do lançamento para atribuir outra. Escolha **Sem categoria** e salve para limpar a classificação, registrando a decisão manual. O Livro-caixa atualiza os resultados e os totais com os filtros ativos. As categorias usam nome e hachura conforme os tokens do tema.

Os formulários do Livro-caixa usam [FormDialog](src/components/common/FormDialog.tsx) para compartilhar título, conteúdo rolável e ações. O tema MUI define a moldura, o espaçamento e o botão destrutivo. Em caso de erro ao salvar, o diálogo mantém os campos preenchidos para uma nova tentativa.

`HistoryActions` reúne os controles responsivos e `HistoryDialogs` compõe os formulários
e as confirmações. A página mantém a coordenação das ações, a apresentação de conflitos
e o foco; `useHistory` continua responsável pelas consultas e alterações do Livro-caixa.

Ao paginar por teclado, o foco segue para a página carregada. Se a consulta falhar, o foco vai para **Tentar novamente**, que repete a consulta com os mesmos filtros. Ao conferir em desktop e celular, selecione um mês sem lançamentos para verificar a mensagem de vazio e os totais zerados.

### Verificação da classificação

Use uma instância local com PostgreSQL e dados fictícios. Para incluir um registro que simula a origem importada antes de os importadores estarem disponíveis, siga o [exemplo do backend](../backend/README.md#verificação-relacional-da-classificação).

1. No desktop e no celular, crie duas categorias. Tente cadastrar novamente um dos nomes e confira a mensagem de duplicidade no diálogo.
2. Combine o mês e a conta de teste com **Despesa** e **Sem categoria**. Role dentro da moldura até o fim da lista ou acione **Carregar mais lançamentos** pelo teclado. Confira que os registros anteriores permanecem na lista, os próximos aparecem abaixo e os totais continuam representando todo o período filtrado.
3. Use a categoria exibida na linha para classificar um lançamento manual e o registro que simula a importação. Confira se cada lançamento sai de **Sem categoria**, aparece na categoria escolhida e altera os totais dos filtros correspondentes. Troque a categoria e depois salve como **Sem categoria** para limpar.
4. Simule uma falha de rede na consulta ao histórico e use **Tentar novamente** após restaurar a conexão. Confira se o histórico mantém filtro e página. Se apenas o catálogo falhar, o histórico continua disponível. Ao repetir a consulta do catálogo por teclado, o foco segue para **Nova categoria** quando ela volta a ficar disponível.

### Seletor de mês

No Resumo pessoal, abra o mês no título do celular ou no controle ao lado do título no desktop. **Ano** abre a escolha do ano e volta à grade de meses. Selecionar um mês atualiza o Resumo. **Ir para hoje** usa o mês atual em Fortaleza. A aba **Período** fica indisponível enquanto a API oferece somente o Resumo mensal.

Resumo, Livro-caixa e Limites usam o mês do endereço, por exemplo `/summary?mes=2026-11`. Os links entre essas telas levam o mês escolhido. Recarregar mantém o mês; Voltar e Avançar recuperam a tela e o mês daquela visita. Endereços antigos com `?month=` continuam válidos. Ao entrar sem mês válido, a aplicação usa o mês atual em Fortaleza.

Quando o mês atual ainda não tem lançamentos ativos, o Resumo mostra os totais zerados, a gata dormindo e até quatro lançamentos do mês anterior. O link de revisão abre esse mês no Livro-caixa. Uma transferência ativa já encerra o estado inicial, mesmo com receitas e despesas zeradas.

Os meses com lançamentos ativos recebem destaque. Meses passados vazios continuam acessíveis. A opção de comparar com o mês anterior controla a exibição das maiores altas de gastos quando a API retorna uma comparação. Esc fecha o seletor e devolve o foco ao botão de abertura.

### Limites mensais por categoria

Com uma sessão ativa, abra `/limits`. O seletor começa no mês atual em Fortaleza e atualiza a consulta ao trocar de período. Também é possível abrir um mês diretamente, por exemplo `/limits?mes=2026-10`.

Se o navegador apresentar um campo de texto para o mês, digite no formato `AAAA-MM`. A consulta muda quando o valor está completo e válido.

Use **Novo limite** para escolher uma categoria sem teto e informar o valor em reais. O teto é recorrente. O mês selecionado determina o gasto, o restante e o excedente exibidos na tabela do desktop ou na lista do celular. Use **Editar** para mudar o valor e **Excluir** para remover o teto de todos os meses.

#### Verificação dos limites

Use um PostgreSQL descartável com dados fictícios e repita o fluxo em desktop e celular.

1. Crie as categorias **Mercado** e **Transporte** no Livro-caixa. Em `/limits?mes=2026-10`, crie tetos de R$ 500 e R$ 200. Confira os estados vazio e de carregamento e repita a consulta após uma falha de rede simulada. Tente salvar um valor com três casas decimais.
2. Classifique R$ 450 em despesas de Mercado no mês e confira R$ 50 restantes. Acrescente R$ 100 em despesas e confira R$ 50 excedidos. Em novembro, o teto é o mesmo e o gasto começa em zero.
3. Volte para outubro. Recategorize a despesa de R$ 100 para Transporte no Livro-caixa e confira os dois limites. Uma transferência própria fica fora do gasto. Use a [carga relacional do cartão](../backend/README.md#verificação-relacional-de-faturas) para conferir compras que caem em meses posteriores.
4. Edite um teto e confira o novo valor em ambos os meses. Cancele uma exclusão, depois confirme e veja o teto desaparecer nos dois meses. Confira que os lançamentos continuam no Livro-caixa.

## Entrada de demonstração

No Compose normal, **Experimentar a demonstração** abre `/demo/summary` sem cadastro. O visitante navega por um cenário fictício de novembro de 2026, simula a importação de uma compra e acompanha a mudança no Livro-caixa e no Resumo. A simulação usa a memória da aba e recomeça ao sair ou atualizar a página. Essa área funciona localmente no navegador. Para apontar o botão para outra instalação de demonstração, configure seu endereço público em `VITE_DEMO_URL` no build.

**Entrar com minha conta** usa a sessão da API e abre o espaço pessoal. O alvo Docker `private-local` compila com `VITE_PRIVATE_ENTRY=true`: na raiz, uma sessão válida abre o Resumo e um visitante sem sessão vê apenas o formulário de login. As rotas de demonstração ficam fora desse build.

## Executando sem Docker

Instale as dependências:

```bash
npm install
```

Crie o arquivo `.env`:

```env
VITE_API_URL=http://localhost:8080
```

Execute:

```bash
npm run dev
```

## Executando com Docker

Pela raiz do projeto:

```bash
docker compose up frontend
```

## Qualidade de código

Lint:

```bash
npm run lint
```

Testes:

```bash
npm run test:run
```

Em um clone novo, execute `npm ci` em `frontend/`. O script de instalação configura os hooks em `frontend/.husky/_`, que você pode conferir com `git config --get core.hooksPath`. O commit verifica os arquivos preparados e o push roda lint e testes do frontend.

## Build

```bash
npm run build
```

## Publicando na Vercel com a API no Render

Na Vercel, selecione `frontend` como **Root Directory** e **Vite** como preset.
Use `npm run build` como comando de build e `dist` como diretório de saída.
Deixe `VITE_API_URL` sem valor no ambiente de build da Vercel para que o navegador
chame `/api` pela origem `*.vercel.app`.

Depois de criar o serviço no Render, abra [vercel.json](vercel.json) e substitua
**`https://render.example.invalid`** pela URL pública HTTPS do serviço, sem barra
final. Mantenha o sufixo `/api/:path*` no destino. Por exemplo, para o serviço
`eora-api-exemplo.onrender.com`, o destino fica
`https://eora-api-exemplo.onrender.com/api/:path*`. A primeira regra encaminha
as chamadas da API. A regra seguinte permite abrir e atualizar rotas do React
como `/history` e `/login` diretamente no navegador.

As chamadas pela origem da Vercel permitem usar os cookies de sessão e CSRF atuais.
No Render, confira que a API responde por HTTPS sem ciclo de redirecionamento.
O Render termina o TLS na borda, e a API em Production precisa reconhecer o
protocolo original conforme a [configuração de rede do backend](../backend/README.md#configuração-de-rede).

### Aceite da publicação

1. Abra `/history` em uma janela sem sessão. Confira que a interface abre o login.
2. Confira que `GET /api/account` na origem da Vercel retorna `401` com
   `Cache-Control: no-store`.
3. Entre com um usuário fictício, crie um lançamento e atualize o Livro-caixa.
   Confira que as chamadas da aplicação usam `*.vercel.app/api/...`, que a sessão
   persiste e que a gravação passa pela validação CSRF.
4. Saia e confira que `GET /api/account` volta a retornar `401`.
