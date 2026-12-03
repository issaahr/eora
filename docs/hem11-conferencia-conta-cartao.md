# HEM-11 · Conferência opcional com sua conta e seu cartão

**Esta conferência é opcional.** O Eora só lê os dados no banco. Ao autorizar a conexão em **Importar**, o Eora grava os lançamentos importados no Histórico da sua instalação local.

O titular compara duas leituras do Meu Pluggy com o extrato e as faturas do banco. O resultado serve ao aceite da HEM-11 e à verificação ponta a ponta da HEM-13. [HEM-11](https://github.com/issaahr/eora/issues/11) · [HEM-13](https://github.com/issaahr/eora/issues/13)

## Preparar a amostra

1. Conclua a [validação fictícia](hem11-local-security.md) e confira HTTPS, sessões, logs e proteção dos segredos no ambiente privado que receberá os dados. O ensaio descartável usa o perfil `Disabled`. Prepare o perfil `MeuPluggy` na instalação pessoal seguindo o [guia de perfis e autorização](bank-connections.md#autorizar-e-renovar-no-meu-pluggy).
2. Autorize no banco uma conta e um cartão seus, de preferência a conta usada para pagar a fatura. Se forem de bancos diferentes, autorize cada vínculo. No Dashboard, confirme o compartilhamento do item espelhado com a aplicação. Guarde os identificadores e as credenciais em privado.
3. Separe o extrato, duas faturas fechadas consecutivas e, quando disponível, a fatura em aberto. Escolha uma compra à vista, parcelas de uma mesma compra e um pagamento identificável no extrato. Inclua uma compra feita em um mês e cobrada no seguinte quando houver. Use movimentos existentes.

## Conferir a carga inicial

Entre no Eora com o usuário configurado como titular. Em **Importar → Conectar banco**, informe o item da instituição. Se ela já estiver vinculada, confira a origem existente antes de renovar. Acompanhe o estado e o horário da última leitura em **Importar**. Confira as contas, o lote, suas pendências e os lançamentos no Histórico. Registre em privado a janela observada e os vínculos internos necessários para reconhecer os mesmos registros na segunda leitura.

| Cenário | O que comparar | Critério |
| --- | --- | --- |
| Conta | Moeda, direção, valor e data dos movimentos no extrato e no Histórico | A conta e o período cobertos são identificáveis. Lacunas ficam registradas. |
| Compra à vista | Data da compra, fatura que contém a cobrança e vencimento | A cobrança entra uma vez no mês da fatura confirmada ou do mês revisado. Uma previsão permanece fora do consolidado e do limite. |
| Compra parcelada | Valor de cada parcela, número e quantidade quando disponíveis, fatura e vencimento | Cada parcela entra no próprio mês. Confira se a compra inteira também apareceu e se há parcelas futuras ainda sem confirmação. |
| Pagamento | Débito no extrato, evidência do pagamento da fatura e cobertura das compras | O pagamento identificado e coberto é transferência entre contas próprias. Quando só o pagamento aparece, a cobertura fica incompleta e o caso segue para revisão. |

Para esclarecer uma divergência na origem, use um cliente local com o item e as contas da amostra. Confira o consentimento em `GET /items/{itemId}` e percorra as páginas de `GET /accounts?itemId={itemId}`. Nas páginas de `GET /v2/transactions?accountId={accountId}`, compare a referência da fatura em `creditCardMetadata.billId` com o ID e o vencimento em `GET /bills?accountId={accountId}`. Quando disponíveis, confira também o número da parcela, o total de parcelas e os pagamentos da fatura. Repita a comparação na mesma janela da segunda leitura.

Mantenha a chave de API em memória e os dados de conferência fora do checkout, dos logs e das capturas compartilhadas. As regras do Eora estão no [escopo do MVP](project-scope.md) e no [contrato de ingestão](ingestion-contract.md).

## Repetir após uma atualização

1. Aguarde uma atualização da origem no Meu Pluggy e a leitura automática correspondente no Eora. Quando possível, atravesse o fechamento da fatura. Confira a atualização do provedor e o horário da última leitura do aplicativo. Uma segunda consulta à mesma captura só comprova repetibilidade.
2. Compare a mesma janela. Para cada movimento da amostra, confira se ID, data, status ou vínculo com a fatura mudaram. Verifique se o Histórico preservou lançamentos, classificação e decisões de mês. Registre separadamente movimentos novos, ausentes na janela e pendências que pedem conferência.
3. Se houver renovação, use **Reconectar** na origem da instituição. Quando houver suspensão por mudança ou colisão de IDs, siga a [conferência de referências alteradas](bank-connections.md#conferir-referências-alteradas). Só confirme correspondências comprovadas. Se um movimento saiu da janela, confira que seu histórico continua preservado.
4. Para verificar a retomada, acompanhe a próxima leitura após uma interrupção observada ou o reprocessamento de um lote disponível em **Importar**. Anote qual operação ocorreu. Confirme que o mesmo movimento não gerou outra despesa e que as decisões anteriores foram preservadas. Em releitura parcial, confira os itens ausentes antes de concluir sobre a cobertura. O [contrato de vínculo e releitura](../backend/README.md#vínculo-pessoal-e-releitura) descreve esses resultados.

## Registrar o aceite

Na #11, preencha uma linha por cenário. Descreva as condições observadas de acesso, a abrangência do histórico, se houve dois ciclos distintos e que limitações afetam o uso contínuo. Se uma transição ou retomada não aconteceu, marque **não observado**. Na #13, referencie o registro da carga inicial, da atualização automática e da retomada quando houver evidência de cada uma.

| Cenário | Estado | Evidência compartilhável |
| --- | --- | --- |
| Conta, compra à vista, parcela, pagamento, atualização ou retomada | Confirmado, exige revisão ou não observado | Comportamento observado, regra aplicável e lacuna a acompanhar |

Publique apenas conclusões por tipo de evento. Extratos, faturas, valores reais, datas exatas, estabelecimentos, identificadores, credenciais e respostas do provedor ficam em privado.
