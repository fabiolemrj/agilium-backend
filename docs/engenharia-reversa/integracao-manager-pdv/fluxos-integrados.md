# Fluxos integrados

## Venda

1. PDV abre venda somente com caixa aberto.
2. Venda cria UUID, sequencial, estoque, caixa e PDV.
3. Itens sao lancados em objeto.
4. Pagamentos sao lancados em moedas/formas.
5. Servico insere venda, itens, pagamentos e espelho.
6. Estoque e retirado ao efetivar.
7. Fiscal tenta emitir NFC-e.
8. Venda autorizada e atualizada com status, chave, XML e documento fiscal.
9. Gaveta pode ser aberta.
10. Manager consulta/cancela/relatoria a venda.

Evidencias:
- [PDV/untVenda.pas](../../../PDV/untVenda.pas):973-1010
- [Servicos/untServicoVenda.pas](../../../Servicos/untServicoVenda.pas):509-703
- [PDV/untVenda.pas](../../../PDV/untVenda.pas):300-440

## Caixa

1. Caixa e associado a turno, PDV e estoque.
2. Sangria/suprimento criam movimento dentro da transacao.
3. Fechamento totaliza vendas, sangrias e suprimentos.
4. Manager consulta ou corrige dados do caixa.

Evidencia: [PDV/untMovCaixa.pas](../../../PDV/untMovCaixa.pas):55-88 e [PDV/untFecharCaixa.pas](../../../PDV/untFecharCaixa.pas):76-105.

## Cancelamento

PENDENTE: confrontar a tela do Manager com o metodo do PDV para confirmar quais atributos e compensacoes fiscais/financeiras sao realizados em conjunto.
