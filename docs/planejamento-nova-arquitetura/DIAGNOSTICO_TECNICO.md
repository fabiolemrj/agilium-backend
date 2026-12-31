# Diagnostico tecnico inicial

## Fatos confirmados

- O ecossistema possui dois projetos Delphi independentes.
- Ambos usam VCL/VCL.Win32.
- Ambos usam `TSQLConnection` e DBExpress.
- O banco esta configurado por INI, com dados sensiveis fora da documentacao.
- O PDV possui venda, pagamento, caixa, turno, estoque, NFC-e e perifericos.
- Compras, devolucoes, inventario e contas existem no Manager.
- O repositorio possui 77 DDL MySQL legiveis.
- Manager e PDV reutilizam unidades, modelos e servicos comuns.

## Lacunas

- schema ativo nao confrontado com DDL;
- TEF/PINPAD nao confirmado;
- retorno de estoque no cancelamento nao implementado;
- concorrencia real nao validada;
- procedures, triggers e views nao comprovados;
- hospedagem MySQL nao definida;
- autenticacao moderna nao definida.

## Riscos prioritarios

| Risco | Impacto | Resposta inicial |
|---|---|---|
| Banco compartilhado divergente | Alto | Congelar schema e definir proprietario |
| Duplicidade de venda/pagamento | Critico | Idempotencia e chave unica |
| Divergencia de estoque | Critico | Transacao e reconciliacao |
| Regras fiscais | Critico | Homologacao XML/status/cancelamento |
| Dependencia de periferico | Alto | Avaliar Local Service |
| Senhas legadas | Alto | Plano de compatibilidade sem migracao perigosa |
