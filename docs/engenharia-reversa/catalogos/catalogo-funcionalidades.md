# Catalogo funcional inicial

## Identificadores

| ID | Funcionalidade | Projeto | Evidencia | Estado |
|---|---|---|---|---|
| FN-001 | Inicializar aplicacao em unica instancia | Ambos | DPR | CONFIRMADO |
| FN-002 | Atualizar configuracao/versao por parametro | Ambos | DPR: atualizaVersao | CONFIRMADO |
| FN-003 | Conectar ao banco por INI | Ambos | Tmodprinc.DataModuleCreate | CONFIRMADO |
| FN-004 | Administrar cadastros gerais | Manager | DPR: untCad* / untLst* | CONFIRMADO |
| FN-005 | Controlar estoque | Ambos | untServicoEstoque e telas | CONFIRMADO |
| FN-006 | Registrar venda | PDV | untVenda, untPagamento | CONFIRMADO |
| FN-007 | Cancelar item de venda | PDV | untVenda.btnCancelarItemClick | CONFIRMADO |
| FN-008 | Efetuar pagamento em varias formas | PDV | untPagamento | CONFIRMADO |
| FN-009 | Movimentar caixa com sangria/suprimento | PDV/Manager | untMovCaixa, untServicoCaixa | CONFIRMADO |
| FN-010 | Fechar caixa | PDV/Manager | untFecharCaixa | CONFIRMADO |
| FN-011 | Emitir NFC-e | Ambos | untDMServicoNFCe | CONFIRMADO |
| FN-012 | Cancelar NFC-e | Ambos | untDMServicoNFCe/ServicoVenda | CONFIRMADO |
| FN-013 | Abrir gaveta | PDV | untDMServicoGaveta | CONFIRMADO |
| FN-014 | Integrar balanca serial | PDV | untVenda campos de serial | CONFIRMADO |
| FN-015 | Administrar permissoes | Manager | ca_areas/ca_permissoes | CONFIRMADO |
| FN-016 | Integrar Site Mercado | Manager | untServicoSiteMercado | PENDENTE |

Futuros agentes nao devem declarar FN-016 documentada sem reconstruir o fluxo.
