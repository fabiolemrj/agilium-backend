# Plano de migracao incremental

## Fase 1 — Fundacao

- schema ativo;
- autenticacao adaptadora;
- banco compartilhado;
- observabilidade;
- Docker local.

## Fase 2 — Funcionalidades de baixo risco

- consultas;
- cadastros simples;
- relatorios;
- configuracoes nao criticas.

## Fase 3 — Operacoes financeiras e estoque

Somente apos homologacao:

- produtos;
- estoque;
- caixa;
- venda;
- pagamento;
- devolucao;
- pedidos.

## Fase 4 — Fiscal e perifericos

- NFC-e;
- cancelamento;
- contingencia;
- impressao;
- gaveta;
- balanca;
- LEF/PINPAD se confirmado.

## Regras

- homologacao isolada por funcionalidade;
- rollback por fatia;
- sem desligamento automatico;
- matriz de paridade atualizada.
