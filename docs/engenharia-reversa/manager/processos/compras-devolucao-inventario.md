# Manager — compras, devolucao e inventario

## Compras

CONFIRMADO NO CODIGO:

A efetivacao de compra:

1. Le compra e itens.
2. Converte quantidade pela relacao de unidade.
3. Atualiza custo medio e ultimo valor de compra.
4. Opcionalmente atualiza preco de venda.
5. Registra entrada em estoque.
6. Cadastra EAN ausente no produto.
7. Opcionalmente gera lancamento na conta de estoque.
8. Atualiza saldo das contas.
9. Marca compra como efetivada.

O controle contabil depende da configuracao `CONTA_IDCONTAESTOQUE`.

Evidencia: [untServicoCompra.pas](../../../Servicos/untServicoCompra.pas):151-289.

Cancelamento de compra:

- Desvincula historico do lancamento contabil.
- Exclui lancamento contabil correspondente.
- Retira itens do estoque.
- Atualiza saldo da conta.
- Marca compra cancelada.

Evidencia: [untServicoCompra.pas](../../../Servicos/untServicoCompra.pas):71-149.

## Devolucao

CONFIRMADO NO CODIGO:

A devolucao efetiva:

1. Consulta devolucao, venda, caixa, motivo e estoque.
2. Consulta itens devolvidos.
3. Registra entrada no estoque.
4. Marca o item original como devolvido.
5. Atualiza situacao da devolucao.
6. Pode gerar vale-troca.

Evidencia: [untServicoDevolucao.pas](../../../Servicos/untServicoDevolucao.pas):72-210.

## Inventario

CONFIRMADO NO CODICO:

A conclusao bloqueia quando ainda existem itens sem data de analise.

Para cada item concluido:

1. Obtêm custo medio do produto.
2. Calcula diferenca entre estoque e quantidade apurada.
3. Diferenca positiva gera perda.
4. Diferenca negativa gera sobra.
5. Chama `TServicoPerda.InserirPerda` para registrar o acerto.

Evidencia: [untServicoInventario.pas](../../../Servicos/untServicoInventario.pas):106-174.
