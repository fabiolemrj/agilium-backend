# Estrategia de convivencia das versoes

## Estado esperado

```mermaid
flowchart LR
    Delphi[Delphi Manager/PDV] --> MySQL[(Banco compartilhado)]
    Angular[Angular Manager/PDV] --> API[APIs .NET]
    MAUI[Mobile] --> API
    API --> MySQL
```

## Regras

- funcionalidades homologadas podem ser assumidas gradualmente;
- nao ha desligamento automatico;
- novas operacoes devem ser testadas contra o Delphi;
- rotas criticas precisam definir origem oficial;
- dados gerados por uma versao precisam ser validos para a outra.
