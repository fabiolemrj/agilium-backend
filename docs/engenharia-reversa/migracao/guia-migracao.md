# Guia de preparacao para migracao

Esta fase nao implementa migracao.

## Primeiras fronteiras recomendadas

1. Congelar a especificacao de banco e configuracao usada em producao.
2. Capturar os fluxos de venda, pagamento, caixa e fiscal.
3. Criar uma base de testes de regressao a partir de dados nao produtivos.
4. Migrar ou expor os dominios compartilhados por contratos.
5. Implementar o fiscal somente apos validar XML, certificado, ambiente e contingencia.

## Contratos que nao devem ser alterados no inicio

- Estrutura e semantica de venda/venda_item/venda_moeda.
- Estados de venda e item.
- Movimento de caixa e status.
- Totalizacao e impostos ja calculados.
- Chave fiscal e XML armazenado.
- Permissoes por hierarquia/area/tag.

## Ordem incremental sugerida

1. Cadastro e configuracao.
2. Produto/estoque.
3. Caixa e turno.
4. Venda/pagamento.
5. Fiscal.
6. Financeiro/devolucao.
7. Integracoes secundarias.

Os itens sao uma proposta, nao uma decisao confirmada.
