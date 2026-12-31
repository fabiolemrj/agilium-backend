# Requisitos arquiteturais

## Requisitos obrigatorios

| ID | Requisito | Tipo | Status |
|---|---|---|---|
| RA-001 | Duas aplicacoes independentes Manager e PDV | Requisito novo | DEFINIDO |
| RA-002 | Dois frontends Angular independentes | Requisito novo | DEFINIDO |
| RA-003 | Duas APIs .NET independentes | Requisito novo | DEFINIDO |
| RA-004 | Mobile MAUI independente | Requisito novo | DEFINIDO |
| RA-005 | MySQL como banco oficial | Requisito novo | DEFINIDO |
| RA-006 | Docker nos quatro componentes web/API | Requisito novo | DEFINIDO |
| RA-007 | Render como destino planejado | Requisito novo | DEFINIDO |
| RA-008 | Delphi continuar operacional | Premissa | DEFINIDO |
| RA-009 | Coexistencia e migracao por Strangler Fig | Requisito novo | DEFINIDO |
| RA-010 | Preservacao de controle de acesso legado | Requisito novo | PENDENTE DE VALIDACAO |
| RA-011 | Estrategia de banco compartilhado | Requisito novo | PENDENTE |
| RA-012 | Integracao local de perifericos | Requisito novo | PENDENTE |
| RA-013 | Backup, restore e rollback | Requisito novo | PENDENTE |
| RA-014 | Manuais por funcionalidade homologada | Requisito novo | PENDENTE |

## Restricoes

- Sem gravacao concorrente sem regra.
- Sem migracao destrutiva.
- Sem alteracao de schema Delphi sem impacto documentado.
- Sem autentacao Delphi substituida sem aprovacao.
- Sem perda ou duplicidade de venda, pagamento, estoque ou caixa.
