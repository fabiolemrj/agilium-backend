# Integracao Delphi e .NET

## Banco inicial

O modelo inicial recomendado e compartilhar o mesmo MySQL, sujeito a comparacao de schema e regras de concorrencia.

## Regras

- nao duplicar operacoes;
- chave unica para venda;
- transacao para estoque e financeiro;
- idempotencia para integracoes;
- auditoria da aplicacao de origem;
- reconciliacao apos falha.
