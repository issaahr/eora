# Frontend

Aplicação web desenvolvida em React utilizando TypeScript, Vite e Material UI.

<p align="center">
  <img src="https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black" />
  <img src="https://img.shields.io/badge/TypeScript-5.9-3178C6?logo=typescript&logoColor=white" />
  <img src="https://img.shields.io/badge/Vite-8-646CFF?logo=vite&logoColor=white" />
  <img src="https://img.shields.io/badge/Material%20UI-9-007FFF?logo=mui&logoColor=white" />
  <img src="https://img.shields.io/badge/Vitest-4-6E9F18?logo=vitest&logoColor=white" />
</p>

A versão atual abre no Livro-caixa. Use **Nova conta** para cadastrar uma conta manual. Em **Novo lançamento**, selecione **Despesa**, **Receita** ou **Transferência** e confira os totais no histórico do mês. **Editar** abre o lançamento para alteração e **Excluir** pede confirmação. As rotas antigas de Pessoas, Transações e Sumário redirecionam para o Livro-caixa.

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

## Identidade visual Eora

Os tokens de cor, tipografia, espaçamento e dimensões compartilhadas estão em [eoraTokens.ts](src/theme/eoraTokens.ts). O [tema MUI](src/theme.ts) aplica esses valores à paleta, à tipografia e aos componentes. Use papéis da paleta como `text.secondary` e `background.paper`, o espaçamento do tema e a variante `amount` para valores monetários.

A identidade usa EB Garamond no texto, Pirata One nos títulos e na marca e Courier Prime nos valores. As fontes são carregadas no HTML com alternativas locais definidas nos tokens. A marca do cabeçalho herda as cores do tema. O favicon é o SVG estático da V0.

A navegação aparece na barra superior a partir de 720 px e fica fixa na parte inferior em telas menores. O layout usa os mesmos links nos dois tamanhos, indica a página ativa com `aria-current` e reserva espaço para a barra e a área segura do dispositivo. Acrescente os links em [AppLayout.tsx](src/layout/AppLayout.tsx) à medida que os fluxos ficarem disponíveis.

O Livro-caixa mostra uma tabela a partir de 720 px e uma lista abaixo desse ponto. As duas apresentações usam a mesma consulta por mês, conta e página. O quadro de totais representa o mês e a conta selecionados em todas as páginas. A movimentação líquida por conta considera as transferências que entram ou saem da conta.

Os formulários do Livro-caixa usam [FormDialog](src/components/common/FormDialog.tsx) para compartilhar título, conteúdo rolável e ações. O tema MUI define a moldura, o espaçamento e o botão destrutivo. Em caso de erro ao salvar, o diálogo mantém os campos preenchidos para uma nova tentativa.

Ao paginar por teclado, o foco segue para a página carregada. Se a consulta falhar, o foco vai para **Tentar novamente**, que repete a consulta com os mesmos filtros. Ao conferir em desktop e celular, selecione um mês sem lançamentos para verificar a mensagem de vazio e os totais zerados.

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

O projeto utiliza Husky e lint-staged para validações automáticas durante o desenvolvimento.

## Build

```bash
npm run build
```
