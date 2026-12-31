# Manager — integracao com Site Mercado

## Protocolo

CONFIRMADO NO CODIGO:

A integracao usa REST/JSON via Delphi `REST.Client`.

Operacoes confirmadas:

- Login OAuth
- App register
- Envio de produtos
- Consulta de pedido
- Lista de eventos
- Confirmacao de eventos

Evidencia:
- [untDMRest.pas](../../../Site%20Mercado/Agilium%20Site%20Mercado/untDMRest.pas):31-168

## Autorizacao

CONFIRMADO NO CODIGO:

- Login envia `oauth/token`.
- Chamadas autenticadas usam header `Authorization: bearer <token>`.
- Outros fluxos usam `X-Access-Token`.

Nenhum valor de credencial deve ser registrado.

## Processamento de pedido

CONFIRMADO NO CODIGO:

`GerarVendaPedidoSiteMercado`:

1. Consulta pedido, itens e moedas.
2. Exige caixa aberto na maquina do pedido.
3. Seleciona cliente e endereco quando aplicavel.
4. Distribui desconto entre itens.
5. Soma conveniencia, entrega e retirada como acrescimos.
6. Converte PLUs em produtos locais.
7. Trata combo como componentes de composicao.
8. Converte moedas externas para formas locais.
9. Grava venda temporaria.
10. Tenta emitir NFC-e ou gera recibo/pre-venda.
11. Atualiza pedido com dados da venda.

Evidencia: [untServicoSiteMercado.pas](../../../Servicos/untServicoSiteMercado.pas):93-554.

## Riscos

- Mapeamento extenso de moedas externas.
- Integracao depende de IDs externos e tabelas locais.
- Pedido pode referenciar caixa/PDV errado ou indefinido.
- Falha parcial pode deixar pedido e venda em estados divergentes.
