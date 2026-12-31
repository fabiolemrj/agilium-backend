# PDV/Manager — NFC-e

## Tecnologia

CONFIRMADO NO CODIGO:

- ACBR NFe/DFe
- Danfe FastReport
- Certificado/configuracao por empresa
- Schemas em `DOCUMENTOS/SCHEMAS`
- XML e PDF em `DOCUMENTOS`

Evidencia:
- [untDMServicoNFCe.pas](../../../Servicos/untDMServicoNFCe.pas):196-260
- [untServicoNFCe.pas](../../../Servicos/untServicoNFCe.pas):117-155

## Emissao

CONFIRMADO NO CODIGO:

1. Seleciona ambiente homologacao ou producao pela configuracao da empresa.
2. Gera numero da nota.
3. Monta NFC-e a partir de venda temporaria ou venda efetiva.
4. Preenche dados da empresa, produto, cliente e pagamentos.
5. Consulta/gera impostos e IBPT.
6. Envia o lote.
7. Salva autorizacao ou contingencia.

Evidencia: [untDMServicoNFCe.pas](../../../Servicos/untDMServicoNFCe.pas):541-620.

## Contingencia

CONFIRMADO NO CODIGO:

Falhas HTTP `12007` e `12002` ativam emissao offline.

Evidencia: [untDMServicoNFCe.pas](../../../Servicos/untDMServicoNFCe.pas):70-95.

PENDENTE:

- Documentar o fluxo completo de reprocessamento.
- Confrontar estados `STEMISSAO` com as respostas ACBR.

## Cancelamento

CONFIRMADO NO CODIGO:

Cancela evento NFC-e, exige XML da venda e motivo com justificativa. O cancelamento valida cStat 135.

Evidencia: [untDMServicoNFCe.pas](../../../Servicos/untDMServicoNFCe.pas):75-135.

## Inutilizacao

CONFIRMADO NO CODIGO:

Existe metodo para inutilizar faixa de numeracao por CNPJ, ano, modelo, serie e intervalo.

Evidencia: [untServicoNFCe.pas](../../../Servicos/untServicoNFCe.pas):327-343.
