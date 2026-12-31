# Arquitetura do banco

## Banco oficial

MySQL.

## Evidencia inicial

- 77 arquivos DDL confirmados em `bkpbd/script/`;
- tabelas InnoDB em UTF-8;
- chaves estrangeiras presentes em exemplos;
- schema ativo ainda nao confirmado.

## Topologias a comparar

| Modelo | Avaliacao |
|---|---|
| Banco unico compartilhado | Maior compatibilidade inicial, maior concorrencia |
| Bancos separados | Melhor isolamento, maior risco de sincronizacao |
| Hibrido | Migration gradual com dupla escrita ou proxies |

## Recomendacao atual

Manter banco unico compartilhado como hipoteses inicial. Confirmar antes de decidir:

- concorrencia;
- transacoes;
- integridade;
- backup;
- disponibilidade;
- performance;
- origem oficial por tabela.
