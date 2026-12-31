# Manager/PDV — dicionario inicial de dados

## Limitacao

Os scripts em `bkpbd/script/` fornecem nomes de entidades e exportacao, mas nao substituem o schema completo. Campos, tipos, constraints e indices exigem confirmacao no banco ou dump DDL.

## Inventario de DDL

CONFIRMADO NO ARQUIVO:

- 77 arquivos `.txt` em `bkpbd/script/` com `CREATE TABLE`.
- 79 arquivos no diretorio de scripts no inventario inicial.
- Os arquivos sao CREATE TABLE MySQL InnoDB com CHARSET utf8.
- Nao foi executado nenhum script nem verificado se o banco atual coincide com esses arquivos.

Exemplos confirmados:
- [venda.txt](../../../bkpbd/script/venda.txt)
- [cliente.txt](../../../bkpbd/script/cliente.txt)

## Entidades centrais

| Entidade | Campos confirmados por usos diretos | Observacao |
|---|---|---|
| venda | IDVENDA, IDCAIXA, IDCLIENTE, SQVENDA, DTHRVENDA, NUCPFCNPJ, VLVENDA, VLACRES, VLDESC, VLTOTAL, STVENDA, STEMISSAO, TPDOC, TPORIGEM | Inserida por untServicoVenda |
| venda_item | IDVENDA_ITEM, IDVENDA, IDPRODUTO, SQITEM, VLUNIT, NUQTD, VLITEM, VLACRES, VLDESC, VLTOTAL, VLCUSTOMEDIO, STITEM, percentuais IBPT | Inserida por untServicoVenda |
| venda_moeda | IDVENDA_MOEDA, IDVENDA, IDMOEDA, VLPAGO, VLTROCO, NSU, NUPARCELAS | Inserida por untServicoVenda |
| venda_fiscal | IDVENDAFISCAL, IDVENDA, TPDOC, DSXML, STDOCFISCAL, DTHREMISSAO | Atualizada pelo servico fiscal |
| caixa | IDCAIXA, status, turno, PDV, estoque | Confirmado por consultas de servico |
| estoque | retirada por produto/estoque | Confirmado por servico de estoque |

## PENDENTE

- Chaves primarias e estrangeiras.
- Tipos de campos.
- Indices.
- Views.
- Procedures.
- Functions.
- Triggers.
- Constraints.
- Comparacao formal com o schema ativo em ambiente autorizado e somente leitura.

## Resultado parcial da comparacao ativa

Levantamento somente leitura confirmado em 2026-12-24:

- Banco ativo: `happybirthday`.
- MySQL: 5.7.28-log.
- 94 tabelas base.
- 155 chaves estrangeiras catalogadas.
- Nenhuma procedure, function, trigger ou view encontrada.
- 20 tabelas no banco ativo nao possuem DDL correspondente nos arquivos documentados.
- O banco ativo possui tabelas adicionais de autenticacao e permissao: `ca_usuarios`, `ca_perfis`, `ca_permissoes` e `ca_areas`.
- Entidades criticas possuem campos adicionais nao presentes nos DDL antigos, incluindo `venda.TPORIGEM`, `pedido.DTHRCONCLUSAO`, `pedido.NUDISTANCIA`, `pedido_pagamento.VLTROCO` e dados do Site Mercado em `empresa`.
