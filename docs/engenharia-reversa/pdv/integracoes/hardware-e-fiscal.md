# Agilium PDV — integracoes

## Fiscal

CONFIRMADO NO CODIGO:

- Usa ACBrNFe/ACBrDFe.
- Pode emitir NFC-e.
- Pode emitir em contingencia offline.
- Pode consultar status, emitir evento de cancelamento e inutilizar numeracao.
- Pode imprimir DANFE ou DANFE em tela.
- Pode salvar XML no banco.

Evidencia: [Servicos/untDMServicoNFCe.pas](../../../Servicos/untDMServicoNFCe.pas):1-66.

## Contingencia

CONFIRMADO NO CODIGO:

Falhas de comunicacao com HTTP 12007 ou 12002 trocam a forma de emissao para offline e marcam o evento como tratado. Evidencia:
[Servicos/untDMServicoNFCe.pas](../../../Servicos/untDMServicoNFCe.pas):70-95.

O cancelamento de venda fiscal possui regra adicional de 24 horas para NFC-e em [Servicos/untServicoVenda.pas](../../../Servicos/untServicoVenda.pas):145-205.

## Hardware

CONFIRMADO NO CODIGO:

- Gaveta: existe DataModule dedicado e consulta de configuracao por PDV.
- Balança: existe DataModule e campos de modelo, handshake, parity, porta serial, stop/data bits e baud rate na tela de venda.
- Impressoras: cupom de venda, movimento e fechamento selecionam impressora por PDV.

Evidencias:
- [PDV/untVenda.pas](../../../PDV/untVenda.pas):48-68
- [PDV/untMovCaixa.pas](../../../PDV/untMovCaixa.pas):55-88
- [PDV/untFecharCaixa.pas](../../../PDV/untFecharCaixa.pas):76-105

PENDENTE:

- Protocolos TEF/PINPAD nao foram confirmados.
- Leitores de codigo de barras nao possuem confirmacao fora do campo de entrada.
