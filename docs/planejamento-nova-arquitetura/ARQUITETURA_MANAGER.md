# Arquitetura do Agilium Manager

## Aplicacoes

- Frontend: `agilium-manager`
- Backend: `Agilium.Manager.API`
- Domain: `Agilium.Manager.Domain`
- Application: `Agilium.Manager.Application`
- Infrastructure: `Agilium.Manager.Infrastructure`

## Modulos confirmados inicialmente

- autenticacao e empresas;
- usuarios, perfis e permissoes;
- produtos e precos;
- clientes e fornecedores;
- estoque;
- compras;
- devolucoes;
- inventario;
- caixa e turnos;
- vendas e cancelamentos;
- contas a pagar e receber;
- plano de contas;
- fiscal;
- relatorios;
- Site Mercado.

Evidencia: engenharia reversa de Manager e DPR.

## Responsabilidade futura

PENDENTE DE APROVACAO:

- definir quais modulos serao migrados primeiro;
- definir proprietario de escrita por entidade;
- preservar permissao por empresa, perfil e tag.
