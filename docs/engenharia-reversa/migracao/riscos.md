# Riscos de migracao

| ID | Risco | Evidencia | Mitigacao inicial |
|---|---|---|---|
| RSK-001 | Banco compartilhado nao confirmado | INIs independentes | Validar configuracoes e schema em ambiente controlado |
| RSK-002 | Credenciais em INI locais | DataModuleCreate | Migrar segredo para cofre; nao documentar valor |
| RSK-003 | SQL textual espalhado | Servicos | Catalogar queries e preservar transacoes |
| RSK-004 | Divergencias entre Manager e PDV | DPR reutiliza units | Congelar testes integrados |
| RSK-005 | Dependencia de drivers MySQL/DBExpress | DPROJ/DataModule | Definir plataforma e driver alvo |
| RSK-006 | Fiscal depende de ACBR/certificados/XML | DM NFC-e | Ambiente homologado e certificados controlados |
| RSK-007 | Contingencia pode criar documentos divergentes | Forma emissao offline | Reconciliacao por chave/XML/status |
| RSK-008 | Hardware e serial sem tolerancia | Balanca/gaveta | Validar em equipamento real |
| RSK-009 | Versao do banco atualizada pela aplicacao | atualizaBD/areas | Congelar migracoes e nao executar scripts em producao |
| RSK-010 | Cancelamento nao devolve estoque | TODO em untServicoVenda.pas | Definir e testar compensacao antes da migracao |
| RSK-011 | MD5 legado e senha administrativa deterministica | untsenha.pas/globais.pas | Migrar para hash moderno e rotas seguras |
| RSK-012 | REST externo sem retry/idempotencia completa | untDMRest.pas | Definir idempotencia e reconciliacao |
| RSK-013 | Conversao de pedido pode gerar venda parcial | untServicoPedido.pas | Usar transacao e chave unica |
| RSK-014 | Retirada de estoque nao verifica saldo minimo | untServicoEstoque.pas | Validar regra operacional antes de preservar comportamento |
