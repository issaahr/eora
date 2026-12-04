# Escopo do MVP

O Eora é um gerenciador privado de finanças pessoais para uma pessoa com várias contas bancárias, manuais e de cartão. Uma instalação pode atender várias pessoas, cada uma com login próprio e espaço isolado. Cada transação pertence a uma conta do seu espaço. O novo histórico começa vazio, pois os registros do desafio técnico são dados de teste. Núcleos familiares, convites e compartilhamento de gastos ficam para uma entrega posterior. Cada conexão bancária alimenta o espaço pessoal do usuário autorizado. [Decisões da HEM-01](https://github.com/issaahr/eora/issues/1)

## Histórico e classificação

- Sincronização automática pelo Meu Pluggy, importação de planilha e lançamento manual alimentam o mesmo histórico e usam as mesmas categorias internas.
- O importador de planilha apresenta uma prévia e identifica erros por linha. O histórico permite revisar sugestões de categoria e corrigir classificações. Novas importações preservam as correções manuais.
- No Livro-caixa, o titular pode editar descrição e data de um lançamento importado. O valor é editável para planilha enquanto não houver vínculo bancário confirmado. Um novo arquivo de planilha passa pela revisão de duplicatas existente.
- O titular pode riscar um lançamento importado, mantê-lo fora dos totais e restaurá-lo com a mesma identidade. Para riscar uma transferência com aporte vinculado, primeiro é preciso desvincular o aporte.
- Quando uma entrada pode duplicar uma transação existente, ela fica em revisão até a reconciliação. Reprocessar a mesma origem preserva o registro e seus vínculos.
- O ambiente com dados reais exige proteção de credenciais e controle de acesso. A demonstração usa dados fictícios.

## Fechamento mensal e cartão

- O painel usa BRL e mês-calendário no fuso `America/Fortaleza`. Fora do cartão, vale a data da movimentação. Despesas sem categoria entram no total e passam a consumir o limite da categoria quando classificadas.
- Cada compra à vista ou parcela no cartão entra como despesa no mês de vencimento da fatura que a contém ou no mês confirmado pelo usuário. Esse mês também determina o consumo do limite da categoria. A data original da compra aparece no histórico quando disponível.
- Compras com previsão aparecem como provisórias no Histórico, fora do consolidado e dos limites. O usuário pode confirmar ou corrigir o mês pelo Histórico e por Importar. Compras identificadas sem mês plausível ficam em Importar até receber evidência suficiente ou uma decisão do usuário.
- Transferências entre contas próprias ficam fora dos totais de receitas e despesas. O pagamento da fatura é tratado como transferência quando identificado e com cobertura dos lançamentos do cartão. Se chegar só o pagamento, a cobertura fica sinalizada como incompleta e o movimento segue para revisão.

## Limites, metas e navegação

- Os limites são mensais por categoria. O consumo reinicia a cada mês e o resumo mostra quanto resta ou excedeu.
- Metas de economia têm valor-alvo, prazo e aportes explícitos. É possível vincular um aporte a uma transferência própria.
- A navegação abre no Resumo e oferece Histórico, Importar e Metas. O Histórico dá acesso ao novo lançamento. O fluxo de importação dá acesso à revisão de pendências.

## Critérios de aceite

- Conferir um mês com transações das três origens. Resolver uma possível duplicata, recategorizar uma despesa e conferir o efeito no limite. Registrar um aporte e conferir o progresso da meta. Os totais do painel devem bater com o histórico.
- Conferir uma compra à vista cobrada no mês seguinte, uma compra em três parcelas de R$ 300 e o pagamento da fatura. Cada cobrança afeta a despesa e o limite somente no mês da sua fatura. O pagamento não duplica a despesa. A validação com um cartão real faz parte da [HEM-11](https://github.com/issaahr/eora/issues/11).
