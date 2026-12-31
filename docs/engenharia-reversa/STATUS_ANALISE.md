# Status da analise

Atualizacao: 2026-12-22 (inventario, autenticacao, caixa, estoque, compras, devolucao e banco DDL parcialmente analisados).

| Projeto | Modulo | Arquivos analisados | Funcionalidades | Regras | Dependencias | Pendencias | Estado | Proxima atividade |
|---|---|---|---|---|---|---|---|---|
| Ambos | Inventario geral | 2 DPR, 2 DPROJ | Confirmados apenas os executaveis e relacao estrutural | Nenhuma | VCL, DBExpress, Indy, JVCL, FastReport, ACBR | Inventario completo por DPROJ e arquivos externos | PARCIALMENTE DOCUMENTADO | Produzir inventario independente por projeto |
| Manager | Entrada e inicializacao | agilium_manager.dpr, agilium_manager.dproj, untmodprinc.pas | Inicializacao VCL, splash, logon, semaforo de instancia unica, atualizacao opcional | PENDENTE | JVCL, SQLConnection, FastReport, Excel, Indy | Metodo de login e atualizacao | EM ANALISE | Mapear fluxo de DataModuleCreate e login |
| Manager | Arquitetura | agilium_manager.dpr, untmodprinc.pas | Modulos, telas e servicos centralizados | PENDENTE | Banco SQL por INI | INI efetiva e driver ativo | EM ANALISE | Extrair servicos e datamodule |
| Manager | Autenticacao/permissoes | untsenha.pas, globais.pas, untsolicitapermissao.pas | Login, licenca, empresa, perfil, tags | 5 regras confirmadas | ca_usuarios, ca_areas, ca_permissoes | Algoritmo completo de verificacao | DOCUMENTADO | Confrontar com testes de permissoes |
| PDV | Entrada e inicializacao | PDV/agilium_pdv.dpr, PDV/agilium_pdv.dproj, PDV/untmodprinc.pas | Inicializacao VCL, splash, logon, semaforo, atualizacao opcional | PENDENTE | JVCL, SQLConnection, FastReport, Excel, Indy | Login e hardware | EM ANALISE | Mapear venda, caixa e hardware |
| PDV | Fluxo de venda | untVenda.pas, untPagamento.pas | Nova venda, item, pagamento, cancelamento | Parcial | Servicos comuns e banco | Persistencia final e estoque | PARCIALMENTE DOCUMENTADO | Confirmar InserirVenda/EfetivarVenda |
| PDV | Turnos e caixa | untServicoTurno.pas, untServicoCaixa.pas, untMovCaixa.pas, untFecharCaixa.pas | Abertura, sangria, suprimento, fechamento | Confirmadas | caixa, caixa_mov, caixa_moeda, turno | Excecoes concorrentes | DOCUMENTADO | Validar com cenarios reais |
| PDV | Estoque na venda | untServicoEstoque.pas, untServicoVenda.pas | Retirada simples/composta e historico | Confirmadas | estoque_prod, estoquehst, prod_composicao | Saldo minimo e concorrencia | PARCIALMENTE DOCUMENTADO | Confirmar efetivacao completa |
| PDV | Fiscal/hardware | untDMServicoNFCe.pas, untVenda.pas, DM gaveta/balanca | NFC-e, contingencia, gaveta, balanca | Parcial | ACBR, serial, impressora | TEF/PINPAD e parametros reais | PARCIALMENTE DOCUMENTADO | Validar transacoes fiscal/hardware |
| Manager | Compras/devolucao/inventario | untServicoCompra.pas, untServicoDevolucao.pas, untServicoInventario.pas | Efetivar compra, devolucao e inventario | Confirmadas | compra, estoque, devolucao, inventario | Transacoes completas e rollback | PARCIALMENTE DOCUMENTADO | Revisar excecoes e consistencia |
| Manager | Contas financeiras | untServicoContasPagar.pas, untServicoContasReceber.pas | Parcelamento, consolidacao e plano de contas | Confirmadas | contas_pagar, contas_receber, planoconta_lanc | Parcelamento e reversao | PARCIALMENTE DOCUMENTADO | Validar SQL de todas as parcelas |
| Manager/PDV | Pedidos | untServicoPedido.pas | Aprovar pedido, converter venda, cancelar/desfazer aprovacao | Confirmadas | pedido, pedido_item, pedido_pagamento, pedido_venda | Cancelamento parcial e rollback | PARCIALMENTE DOCUMENTADO | Revisar todas as transicoes |
| Manager | Site Mercado | untDMRest.pas, untServicoSiteMercado.pas | REST, OAuth, pedidos, produtos e eventos | Confirmadas | pedido_sitemercado e tabelas auxiliares | Divergencia externa e retry | PARCIALMENTE DOCUMENTADO | Catalogar endpoints e estados |
| Ambos | NFC-e | untServicoNFCe.pas, untDMServicoNFCe.pas | Emissao, contingencia, cancelamento e inutilizacao | Confirmadas | venda_fiscal, nf_inutil, venda | Reprocessamento e estados | PARCIALMENTE DOCUMENTADO | Mapear estados e excecoes |
| Ambos | Cancelamento de venda | untCancelarVenda.pas, untServicoVenda.pas | Fiscal, registro de cancelamento e vales | Confirmadas | venda, venda_fiscal, venda_cancel | Retorno ao estoque nao implementado | PARCIALMENTE DOCUMENTADO | Implementar criterio de estoque na migracao |
| Integracao | Manager/PDV | DPRs e DataModules | Codigos compartilhados e possivel banco compartilhado | Nenhuma | Arquivos .ini e codigo comum | Comprovar banco, tabelas e mensagens | EM ANALISE | Comparar configuracoes e SQL |
| Banco | Venda/itens/pagamentos | untServicoVenda.pas, scripts DDL | venda, venda_item, venda_moeda, venda_fiscal | Nenhuma | Estrutura SQL direta e 77 arquivos DDL | Schema ativo, campos e indices | PARCIALMENTE DOCUMENTADO | Obter schema completo sem alterar banco |
| Agente especializado | Documentacao do agente | AGENT_GUIDE.md, README.md, STATUS_ANALISE.md | Prompt de sistema, inicializacao, configuracao e auditoria | Nao aplicavel | Documentacao da engenharia reversa | Validacao em plataforma externa | PARCIALMENTE DOCUMENTADO | Configurar e testar o agente na plataforma usada |

## Marcos confirmados

- Os dois projetos existem e possuem DPR independentes.
- Ambos usam `TSQLConnection`/DBExpress e uma `TDataModule` chamada `Tmodprinc`.
- Os DPRs registram o projeto como VCL para Windows e executam uma unica instancia por semaforo.
- Ambos suportam o parametro `atualizaVersao`.
- Os bancos sao configurados por INI em DataModuleCreate.
- O PDV referencia unidades da raiz do Manager, indicando acoplamento de codigo-fonte.
- Foram confirmadas 77 tabelas por arquivos CREATE TABLE em bkpbd/script/.
- O controle de caixa usa transacao ReadCommitted.
- Compras efetivadas entram em estoque e podem gerar lancamentos no plano de contas.
- Devolucoes efetivadas retornam itens ao estoque e marcam venda_item como devolvido.

## Bloqueios

- O schema ativo nao foi confrontado com os arquivos DDL.
- Procedures, triggers e views nao foram confirmados em arquivos legiveis.
- Fluxo completo de efetivacao de venda temporaria ainda precisa de revisao final.
- TEF/PINPAD nao foi confirmado.
- Cancelamento nao devolve automaticamente itens ao estoque.
- Contato de cliente, telefone fiscal e alguns campos de homologacao possuem TODO no codigo.
- Credenciais nao devem ser consultadas ou reproduzidas.
