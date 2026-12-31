# Plano de consolidacao do schema ativo

## Objetivo

Confrontar os 77 arquivos DDL documentados em `bkpbd/script/` com o schema efetivamente usado pelo Delphi, sem alterar dados, estrutura ou configuracoes.

## Pre-condicoes

- Ambiente de homologacao ou instancia autorizada.
- Usuario somente leitura no MySQL.
- Confirmacao do banco apontado pelas INIs do Manager e do PDV sem registrar senha ou usuario.
- Versao conhecida do MySQL.
- Backup recente e restauravel antes de qualquer atividade fora desta leitura.

## Regras

- Nao executar os CREATE TABLE contra o banco ativo.
- Nao executar scripts de zeragem ou carga.
- Nao registrar valores de credenciais em documentos.
- Nao alterar objetos durante o levantamento.
- Distinguir tabela presente no DDL, tabela ausente no DDL e objeto encontrado apenas no banco ativo.

## Levantamento somente leitura

Registrar em uma tabela de trabalho local:

1. Nome e versao do banco;
2. Engine, charset e collation por tabela;
3. Colunas, tipos, nulos e defaults;
4. Chaves primarias;
5. Indices;
6. Chaves estrangeiras;
7. Views;
8. Procedures;
9. Functions;
10. Triggers;
11. Eventos, se aplicavel;
12. Variaveis relevantes de transacao e tempo.

Consultas de referencia:

```sql
SELECT TABLE_NAME, ENGINE, TABLE_COLLATION
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_TYPE = 'BASE TABLE';

SELECT TABLE_NAME, COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE,
       COLUMN_DEFAULT, EXTRA
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
ORDER BY TABLE_NAME, ORDINAL_POSITION;

SELECT TABLE_NAME, CONSTRAINT_NAME, CONSTRAINT_TYPE
FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS
WHERE TABLE_SCHEMA = DATABASE();

SELECT *
FROM INFORMATION_SCHEMA.REFERENTIAL_CONSTRAINTS
WHERE CONSTRAINT_SCHEMA = DATABASE();

SELECT ROUTINE_TYPE, ROUTINE_NAME
FROM INFORMATION_SCHEMA.ROUTINES
WHERE ROUTINE_SCHEMA = DATABASE();

SELECT TRIGGER_NAME, EVENT_MANIPULATION, EVENT_OBJECT_TABLE
FROM INFORMATION_SCHEMA.TRIGGERS
WHERE TRIGGER_SCHEMA = DATABASE();

SELECT TABLE_NAME, VIEW_DEFINITION
FROM INFORMATION_SCHEMA.VIEWS
WHERE TABLE_SCHEMA = DATABASE();
```

Para cada entidade central, confirmar tambem o `SHOW CREATE TABLE` no banco ativo e comparar:

- caixa;
- venda;
- venda_item;
- venda_moeda;
- venda_fiscal;
- estoque_prod;
- estoquehst;
- pedido;
- pedido_item;
- pedido_pagamento;
- contas_pagar;
- contas_receber;
- funcionario;
- empresa;
- permissao/areas relevantes confirmadas no legado.

## Matriz de decisao

| Estado | Classificacao | Decisao |
|---|---|---|
| Objeto igual no DDL e no banco ativo | CONFIRMADO | Pode servir de referencia inicial |
| Objeto no banco ativo ausente no DDL | PENDENTE DE APROVACAO | Cadastrar como extension/versionamento legado |
| Objeto no DDL ausente no banco ativo | PENDENTE DE APROVACAO | Nao criar automaticamente |
| Diferenca de coluna, tipo, default ou constraint | BLOQUEIO | Definir origem oficial e plano de compatibilidade |
| Indices ou FK divergentes | BLOQUEIO | Avaliar concorrencia e integridade antes da migracao |
| Procedure, trigger ou view nao documentados | BLOQUEIO | Mapear comportamento antes de escrever pelo backend |

## Recomendacao topologica

Enquanto o schema ativo nao estiver confirmado, a topologia compartilhada permanece uma hipotese.

Para a coexistencia inicial, preferir somente:

- banco compartilhado;
- leitura validada;
- escritor unico por fatia;
- chave tecnica e idempotencia;
- reconciliacao de estoque, caixa e fiscal;
- rollback por operacao;
- sem migration destrutiva.

Qualquer banco separado ou dupla escrita exige ADR e aprovacao antes da implementacao.

## Criterio de conclusao

A fase somente sera concluida quando existir:

- inventario ativo de tabelas e objetos;
- comparacao campo-a-campo das entidades criticas;
- lista de divergencias;
- decisao sobre banco compartilhado;
- decisao sobre origem oficial por entidade;
- lista de regras transacionais herdadas;
- aprovacao para a primeira fatia de leitura.

## Resultado confirmado em 2026-12-24

Levantamento somente leitura realizado em ambiente local autorizado.

Confirmacoes:

- Banco ativo: `happybirthday`.
- MySQL ativo: 5.7.28-log.
- 94 tabelas base no banco ativo.
- 77 nomes de tabela confirmados por CREATE TABLE nos arquivos DDL.
- 155 chaves estrangeiras e 91 tabelas com chave primaria catalogadas no levantamento inicial.
- Nenhuma procedure, function ou trigger encontrado.
- Nenhuma view encontrada.
- Tabelas de autenticacao confirmadas no banco ativo:
  - `ca_usuarios`;
  - `ca_perfis`;
  - `ca_permissoes`;
  - `ca_areas`.
- `ca_usuarios.senha` foi confirmada como `varchar(40)`, compatível com armazenamento legado em MD5.
- `ca_usuarios.ativo` foi confirmada como `varchar(1)`.

Divergencias:

- 20 tabelas do banco ativo nao possuem DDL correspondente nos arquivos documentados:
  - ajuda;
  - bomba;
  - ca_areas;
  - ca_perfis;
  - ca_permissoes;
  - ca_usuarios;
  - ceps;
  - cidade;
  - config;
  - log_sist;
  - logerro;
  - moeda_sitemercado;
  - pedido_item_sitemercado;
  - pedido_pagamento_sitemercado;
  - pedido_sitemercado;
  - prod_subgrupo;
  - tmp_venda;
  - tmp_venda_espelho;
  - tmp_venda_item;
  - tmp_venda_moeda.
- Os scripts `cst_script_insert.txt` e `ibpt_insert.txt` nao representam definicoes de tabela e nao devem ser classificados como DDL ausentes no banco.
- Os nomes `compras` e `compras_det` possuem arquivos DDL, mas nao sao tabelas base encontradas no banco ativo.
- Colunas adicionais encontradas em entidades criticas:
  - `venda.TPORIGEM`;
  - `pedido.DTHRCONCLUSAO`;
  - `pedido.NUDISTANCIA`;
  - `pedido_pagamento.VLTROCO`;
  - `empresa.CLIENTID_SITEMERCADO`;
  - `empresa.CLIENTSECRET_SITEMERCADO`.

Consequencia:

- A compatibilidade nao pode ser baseada exclusivamente nos 77 DDL antigos.
- O banco ativo deve ser tratado como referencia de estrutura enquanto estiver em uso pelo Delphi.
- Alteracoes do backend devem ser aditivas e aprovadas.
- A tabela legado de autenticacao pode ser consultada somente com usuario e senha de aplicacao de menor privilegio e queries parametrizadas.
- Nenhuma credencial foi registrada neste documento.

## Bloqueios conhecidos

- Credenciais nao devem ser consultadas ou registradas pela documentacao;
- Procedures, triggers e views nao foram confirmados em arquivos legiveis;
- TeF/PINPAD nao foi confirmado;
- Escrita concorrente nao foi validada;
- Cancelamento com retorno de estoque nao foi definido;
- Reconciliacao fiscal nao foi validada.
