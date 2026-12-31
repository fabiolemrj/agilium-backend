# Plano de testes para migracao

| CT | Cenário | Evidencia original | Aceite inicial |
|---|---|---|---|
| CT-001 | Segunda instancia da aplicacao | semaforo DPR | Segunda instancia e bloqueada |
| CT-002 | Cancelar item | untVenda.btnCancelarItemClick | Totais e IBPT recomputados |
| CT-003 | Acrescimo | untPagamento | Acrescimo zera desconto |
| CT-004 | Desconto | untPagamento | Desconto zera acrescimo |
| CT-005 | Pagamento insuficiente | untPagamento.btngravar | Operacao rejeitada |
| CT-006 | Troco com forma sem troco | untPagamento.btngravar | Operacao rejeitada |
| CT-007 | Sangria | untMovCaixa | Movimento confirmado e transacao comitada |
| CT-008 | Sangria com excecao | untMovCaixa | Rollback |
| CT-009 | Fechamento sem sangria | untFecharCaixa | Requer confirmacao |
| CT-010 | NFC-e normal | untDMServicoNFCe | XML/chave/status persistidos |
| CT-011 | Timeout fiscal | untDMServicoNFCe | Contingencia ativada |
| CT-012 | Cancelar NFC-e apos 24h | untServicoVenda | Rejeicao |
| CT-013 | Abrir gaveta | untMovCaixa/DM gaveta | Comando emitido para PDV configurado |
| CT-014 | Login ativo/inativo | globais.pas | Inativo rejeitado, ativo permitido |
| CT-015 | Senha 123456 | untsenha.pas | Alteracao obrigatoria |
| CT-016 | Abrir/fechar turno | untServicoTurno.pas | Numero diario e bloqueio por caixa |
| CT-017 | Compra efetivada | untServicoCompra.pas | Estoque e lancamento contabil conforme configuracao |
| CT-018 | Devolucao | untServicoDevolucao.pas | Entrada em estoque e item marcado devolvido |
| CT-019 | Inventario concluido | untServicoInventario.pas | Perda/sobra gerada ou bloqueio por pendencia |
| CT-020 | Aprovar pedido | untServicoPedido.pas | Venda, relacionamento e status consistentes |
| CT-021 | Cancelar NFC-e dentro de 24h | untServicoVenda.pas | Evento aprovado e venda_cancel criado |
| CT-022 | Cancelar NFC-e apos 24h | untServicoVenda.pas | Operacao rejeitada |
| CT-023 | Pedido Site Mercado | untServicoSiteMercado.pas | Itens, moedas, caixa e NFC-e reconciliados |
