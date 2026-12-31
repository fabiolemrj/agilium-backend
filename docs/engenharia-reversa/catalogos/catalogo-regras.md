# Catalogo de regras de negocio

## Regras confirmadas

| ID | Nome | Condicoes | Resultado | Evidencia |
|---|---|---|---|---|
| RN-001 | Uma instancia por aplicacao | Semaforo ja existe | Nova instancia mostra mensagem e nao continua | agilium_manager.dpr, PDV/agilium_pdv.dpr |
| RN-002 | Banco configurado por INI | Chaves existem | Configura TSQLConnection e abre | untmodprinc.pas |
| RN-003 | Cancelamento reduz totais e impostos | Usuario autorizado e item localizado | STITEM cancelado e valores IBPT reduzidos | PDV/untVenda.pas |
| RN-004 | Acrescimo e desconto sao mutuamente exclusivos | Tela de pagamento aceita alteracao | Acrescimo > 0 zera desconto; desconto > 0 zera acrescimo | PDV/untPagamento.pas |
| RN-005 | Pagamento nao pode ficar insuficiente | TotalPago < total da venda | Mensagem de pagamento incorreto/aborta | PDV/untPagamento.pas |
| RN-006 | Sangria exige caixa valido | Fechamento/movimento iniciado | Transacao SQL abre, executa movimento e comita/rollback | PDV/untMovCaixa.pas |
| RN-007 | Movimento exige descricao | Campo vazio | Exception e rollback | PDV/untMovCaixa.pas |
| RN-008 | Fechamento pode exigir sangria | Usuario aceita ou informa sangria | Sangria opcional antes do fechamento | PDV/untFecharCaixa.pas |
| RN-009 | NFC-e cancelavel em ate 24h | Venda NFC-e emitida | Bloqueia cancelamento apos 24h | untServicoVenda.pas |
| RN-010 | Timeout fiscal vira contingencia | HTTP timeout 12007/12002 | FormaEmissao offline e tratado=true | untDMServicoNFCe.pas |
| RN-011 | Senha local usa MD5 | Login normal | Compara MD5 da senha com ca_usuarios.senha | globais.pas |
| RN-012 | Usuario precisa estar ativo | Login normal | ATIVO = S e permitido | globais.pas |
| RN-013 | Senha padrao exige troca | Senha = 123456 | Solicita alteracao antes da entrada | untsenha.pas |
| RN-014 | Turno sequencial diario | Empresa e dia atual | NUTURNO = maior turno no dia + 1 | untServicoTurno.pas |
| RN-015 | Turno nao fecha com caixa aberto | Existe caixa aberto no turno | Bloqueia fechamento | untServicoTurno.pas |
| RN-016 | Caixa exige funcionario/turno/PDV | Pre-condicoes ausentes | Exception | untServicoCaixa.pas |
| RN-017 | Caixa nao pode ser aberto em duplicidade | Usuario ja possui caixa aberto | Exception | untServicoCaixa.pas |
| RN-018 | Saldo de caixa | Abertura/vendas/suprimentos/sangrias | Resultado calculado | untServicoCaixa.pas |
| RN-019 | Venda temporaria antecede efetivacao | Pagamento concluido | Grava tmp_venda e detalhes | untServicoVenda.pas |
| RN-020 | Retirada de estoque simples | Venda efetiva | Atualiza estoque_prod e estoquehst | untServicoEstoque.pas |
| RN-021 | Pedido vira venda | Pedido aprovado com caixa aberto | Venda, itens, moedas e relacionamentos | untServicoPedido.pas |
| RN-022 | Desaprovar pedido apos falha fiscal | Venda relacionada encontrada | Cancela venda e exclui relacionamentos | untServicoPedido.pas |
| RN-023 | Cancelamento exige justificativa | Texto menor que 15 caracteres | Operacao abortada | untCancelarVenda.pas |
| RN-024 | Cancelamento NFC-e em 24h | Emissao NFC-e com mais de 24h | Cancelamento fiscal bloqueado | untServicoVenda.pas |
| RN-025 | Retorno de estoque no cancelamento | Cancelamento confirmado | PENDENTE: TODO no codigo | untServicoVenda.pas |

## Regras pendentes

- Calculo de imposto por item.
- Calculo de tributacao e IBPT.
- Restricoes de credito/estoque.
- Validade de vale.
- Prazo de devolucao.
- Parcialidade de pagamento e TEF.
