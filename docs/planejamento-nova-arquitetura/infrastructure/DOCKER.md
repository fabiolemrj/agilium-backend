# Docker

## Servicos obrigatorios

- Agilium Manager Angular;
- Agilium Manager API;
- Agilium PDV Angular;
- Agilium PDV API.

## Padrao recomendado

APIs:

- build multi-stage;
- SDK separado do runtime;
- usuario nao privilegiado;
- porta configuravel;
- health check;
- logs stdout/stderr;
- secrets por ambiente.

Frontends:

- Node no build;
- Nginx na imagem final;
- SPA fallback;
- URLs das APIs por ambiente;
- cache e compressao.
