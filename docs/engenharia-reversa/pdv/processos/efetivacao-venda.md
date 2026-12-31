# PDV — persistencia e efetivacao da venda

## Venda temporaria

CONFIRMADO NO CODIGO:

Ao concluir o pagamento, o sistema cria uma transacao e grava os dados temporarios em:

- `tmp_venda`
- `tmp_venda_item`
- `tmp_venda_moeda`
- `tmp_venda_espelho`

Essas estruturas recebem a venda, itens ativos, formas de pagamento e cupom espelho.

Evidencia:
- [PDV/untVenda.pas](../../../PDV/untVenda.pas):247-300
- [untServicoVenda.pas](../../../Servicos/untServicoVenda.pas):706-840

## Efetivacao

CONFIRMADO NO CODIGO:

Ha confirmacao de efetivacao apos emissao fiscal autorizada. O metodo `EfetivarVendaTemporaria`:

- Consulta itens temporarios.
- Insere o registro em `venda`, `venda_item` e `venda_moeda`.
- Efetua retirada de estoque simples ou composta.
- Atualiza estado/fiscal da venda temporaria.

PENDENTE:

Documentar todas as ramificacoes de `EfetivarVendaTemporaria`, incluindo fallback de produtos compostos e exclusao temporaria.

Evidencias principais:
- [untServicoVenda.pas](../../../Servicos/untServicoVenda.pas):328-370
- [PDV/untVenda.pas](../../../PDV/untVenda.pas):300-440

## Estoque

CONFIRMADO NO CODIGO:

- Produtos simples incrementam/decrementam `estoque_prod`.
- Historico e registrado em `estoquehst`.
- Retirada gera usuario, tipo, descricao e quantidade.
- Produtos compostos/combos exigem leitura recursiva de `prod_composicao`.
- Entrada ou retirada pode criar o registro `estoque_prod` se ele ainda nao existe.
- A retirada nao possui verificacao local de saldo suficiente nesta implementacao.

Evidencias:
- [untServicoEstoque.pas](../../../Servicos/untServicoEstoque.pas):76-198
- [untServicoVenda.pas](../../../Servicos/untServicoVenda.pas):509-703

## Transacao

CONFIRMADO NO CODIGO:

- Nivel de isolamento: `ReadCommitted`.
- Operacoes sao comitadas por `CommitFreeAndNil`.
- Falhas usam `RollbackFreeAndNil`.

Evidencia: [globais.pas](../../../globais.pas):2580-2595.
