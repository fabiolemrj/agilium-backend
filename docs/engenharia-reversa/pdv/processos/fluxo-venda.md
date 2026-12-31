# Agilium PDV — fluxo de venda

## Estado

PARCIALMENTE DOCUMENTADO.

## Entrada

CONFIRMADO NO CODIGO:

[PDV/untVenda.pas](../../../PDV/untVenda.pas) implementa a tela principal de venda com:

- nova venda
- lancamento de produto
- quantidade
- cancelamento de item
- cancelamento de venda
- definir cliente
- finalizar/pagamento
- emissao de documento fiscal
- consulta de preco

Evidencias: [PDV/untVenda.pas](../../../PDV/untVenda.pas):1-115 e 133-180.

## Objetos usados

- `TVenda`
- `TVendaItem`
- `TVendaMoeda`
- `TObjectList` para itens e moedas

O objeto de venda concentra total, acrescimo, desconto e metodos de calculo.

## Cancelamento de item

CONFIRMADO NO CODIGO:

1. Solicita permissao pela tag do botao.
2. Localiza o sequencial do item.
3. Solicita confirmacao.
4. Define `STITEM` como cancelado.
5. Recalcula totais da venda e impostos IBPT.
6. Nao repassa persistencia diretamente nesta etapa, portanto PENDENTE a confirmacao de quando o banco e atualizado.

Evidencia: [PDV/untVenda.pas](../../../PDV/untVenda.pas):133-180.

## Pagamento

CONFIRMADO NO CODIGO:

[PDV/untPagamento.pas](../../../PDV/untPagamento.pas) possui:

- formas de pagamento dinamicas
- NSU
- parcelas
- valor pago
- saldo
- troco
- acrescimo
- desconto
- codigo de barras para vale

Evidencias: [PDV/untPagamento.pas](../../../PDV/untPagamento.pas):1-100 e 122-220.

## Regras confirmadas

- Acrescimo zera desconto, e desconto zera acrescimo.
- A confirmacao do pagamento exige que o total pago cobre o total da venda, salvo o erro de troco com formas que nao permitem troco.

PENDENTE:

- Confirmar metodo final de persistencia da venda.
- Confirmar transacao do lancamento de itens e moedas.
- Confirmar estoque na inclusao/finalizacao.
- Confirmar contingencia fiscal e reprocessamento.
