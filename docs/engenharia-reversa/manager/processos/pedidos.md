# Manager/PDV — pedidos

## Estados

CONFIRMADO NO CODIGO:

Os estados conhecidos em `TServicoPedido` incluem:

- Cancelado
- Aberto
- Aprovado
- Aguardando
- Concluido

Evidencia: [untServicoPedido.pas](../../../Servicos/untServicoPedido.pas):290-332.

## Aprovacao

CONFIRMADO NO CODIGO:

A aprovacao de pedido:

1. Consulta pedido, itens e pagamentos.
2. Exige caixa aberto na maquina atual.
3. Converte pedido em objeto `TVenda`.
4. Converte itens de pedido em `TVendaItem`.
5. Converte formas de pagamento em `TVendaMoeda`.
6. Persiste a venda por `TServicoVenda.InserirVenda`.
7. Insere o relacionamento `pedido_venda`.
8. Insere o relacionamento `pedido_item_venda_item`.
9. Atualiza o status e hora de conclusao do pedido.

Evidencia: [untServicoPedido.pas](../../../Servicos/untServicoPedido.pas):80-263.

## Validacoes

CONFIRMADO NO CODIGO:

O pedido pode ser consultado por:

- saldo para pagamento
- soma das formas de pagamento
- quantidade de itens
- itens sem estoque definido
- itens sem valor
- quantidade zerada

Evidencia:
- [untServicoPedido.pas](../../../Servicos/untServicoPedido.pas):440-485

## Cancelamento

CONFIRMADO NO CODIGO:

O cancelamento simples muda o status para cancelado e a hora de conclusao.

PENDENTE:

- Confirmar se o fluxo cancela venda associada e devolve estoque.
- Confirmar regras de pedido aprovado ou concluido.

Evidencia: [untServicoPedido.pas](../../../Servicos/untServicoPedido.pas):277-288.

## Falha na emissao NFC-e

CONFIRMADO NO CODIGO:

Quando ocorre falha de emissao apos a aprovacao:

1. Localiza venda associada.
2. Localiza PDV da venda.
3. Cancela a venda.
4. Exclui `pedido_venda`.
5. Exclui `pedido_item_venda_item`.
6. Retorna o pedido ao status informado.

Evidencia: [untServicoPedido.pas](../../../Servicos/untServicoPedido.pas):343-374.
