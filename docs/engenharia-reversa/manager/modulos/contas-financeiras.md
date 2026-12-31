# Manager — contas a pagar e receber

## Contas a pagar

CONFIRMADO NO CODIGO:

- Contas podem ser eventuais ou fixas.
- Contas possuem situacao prevista ou consolidada.
- A insercao gera parcelas com ID pai e vencimento.
- Consolidacao cria lancamento no plano de contas e registra data de pagamento.
- Desconsolidacao remove ou desativa o lancamento contabil.

Evidencias:
- [untServicoContasPagar.pas](../../../Servicos/untServicoContasPagar.pas):1-220

## Contas a receber

CONFIRMADO NO CODIGO:

- Contas podem ser parceladas.
- Consolidacao gera lancamento no plano de contas.
- Desconsolidacao reverte ou desativa lancamento.

Evidencia: [untServicoContasReceber.pas](../../../Servicos/untServicoContasReceber.pas):1-220.

PENDENTE:

- Confirmar formatacao e divisao da parcela em todos os caminhos.
- Validar tratamento de parcelamento com valores, vencimentos e lancamentos.
- Confirmar integracao com vendas e pedidos.
