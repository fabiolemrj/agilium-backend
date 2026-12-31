# Arquitetura geral proposta

```mermaid
flowchart LR
    DelphiManager[Agilium Manager Delphi]
    DelphiPDV[Agilium PDV Delphi]

    ManagerWeb[Agilium Manager Angular]
    PDVWeb[Agilium PDV Angular]
    Mobile[Agilium Mobile MAUI]

    ManagerAPI[Agilium Manager API]
    PDVAPI[Agilium PDV API]
    LocalService[Agilium Local Service - candidato]

    MySQL[(MySQL compartilhado ou integrado)]

    ManagerWeb --> ManagerAPI
    PDVWeb --> PDVAPI
    Mobile --> ManagerAPI
    Mobile --> PDVAPI
    PDVWeb --> LocalService

    ManagerAPI --> MySQL
    PDVAPI --> MySQL
    DelphiManager --> MySQL
    DelphiPDV --> MySQL

    LocalService --> PDVAPI
```

## Separacao

As responsabilidades devem ser separadas:

- Manager API gerencia administracao e operacao gerencial;
- PDV API gerencia caixa, venda, pagamento e estoque operacional;
- APIs podem compartilhar banco ou contratos somente quando explicitamente aprovado;
- frontends nao devem se importar diretamente.

## Concorrencia

PENDENTE:

- definir lock, transacao, idempotencia e fontes oficiais;
- definir reconciliacao entre Delphi, APIs e integracoes externas.
