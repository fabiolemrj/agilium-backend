# Dependencias Manager/PDV

| Dependencia | Tipo | Evidencia | Estado |
|---|---|---|---|
| globais.pas | Codigo compartilhado | Referenciado por ambos os DPR | CONFIRMADO |
| untmodprinc.pas | Codigo compartilhado duplicado com variantes | Referenciado pelos dois projetos | CONFIRMADO |
| Servicos/untServicoVenda.pas | Codigo compartilhado | PDV usa unit da raiz | CONFIRMADO |
| Servicos/untServicoCaixa.pas | Codigo compartilhado | Manager/PDV usam servico | CONFIRMADO |
| Classes/untVenda*.pas | Codigo compartilhado | PDV importa da raiz | CONFIRMADO |
| Servicos/untDMServicoNFCe.pas | Codigo compartilhado | Ambos referenciam o DataModule fiscal | CONFIRMADO |
| Banco SQL | Possivel dependência de dados | Ambos usam TSQLConnection e INI | HIPOTESE |
| agilium_manager.ini | Configuracao independente | DataModuleCreate | CONFIRMADO |
| PDV/agilium_pdv.ini | Configuracao independente | DataModuleCreate | CONFIRMADO |

PENDENTE:

- Identificar todas as tabelas compartilhadas por consultas de SQL.
- Confirmar que os executaveis usam o mesmo hostname/banco.
