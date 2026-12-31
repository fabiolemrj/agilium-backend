# Estrategia de rollback

## Banco

Preferir migrations reversiveis e backward-compatible.

Nao considerar suficiente restaurar backup sem reconciliar dados criados depois.

## API

- deploy anterior disponivel;
- health check;
- desativacao de rota nova;
- retorno ao legado.

## Frontend

- build anterior;
- desativacao de feature flag;
- redirecionamento controlado.

## Operacoes criticas

Venda, pagamento, caixa e estoque exigem:

- conciliacao;
- idempotencia;
- auditoria;
- criterio de interrupcao;
- criterio de retomada.
