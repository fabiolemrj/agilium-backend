# PDV/Manager — cancelamento de venda

## Pre-condicoes

CONFIRMADO NO CODIGO:

- Caixa da venda deve estar aberto.
- Venda deve estar ativa.
- Justificativa deve ter ao menos 15 caracteres.
- Venda fiscal NFC-e emitida deve ser cancelada em ate 24 horas.
- Um PDV valido e necessario para cancelar NFC-e.

Evidencias:
- [untCancelarVenda.pas](../../../PDV/untCancelarVenda.pas):85-143
- [untServicoVenda.pas](../../../Servicos/untServicoVenda.pas):186-290

## Cancelamento fiscal

CONFIRMADO NO CODIGO:

Para venda com documento fiscal:

1. Consulta venda fiscal e XML.
2. Verifica prazo da NFC-e.
3. Solicita cancelamento via ACBR.
4. Atualiza `venda_fiscal` para cancelado.
5. Guarda protocolo e XML do cancelamento.
6. Atualiza venda para cancelada.
7. Cria registro em `venda_cancel`.
8. Ativa vales relacionados ao cancelamento.

PENDENTE:

- Confirmar retorno de produtos ao estoque. O codigo possui um `TODO` explicito nesse ponto.

Evidencia: [untServicoVenda.pas](../../../Servicos/untServicoVenda.pas):186-290.
