# Visao geral

## Objetivo

Modernizar o Agilium por uma plataforma distribuida, mantendo o Delphi em operacao e permitindo migracao funcional progressiva.

## Aplicacoes

| Aplicacao | Responsabilidade |
|---|---|
| Agilium Manager Web | Administracao e operacao gerencial |
| Agilium PDV Web | Frente de loja no navegador |
| Agilium Manager API | Contratos e regras administrativas |
| Agilium PDV API | Contratos e regras operacionais de venda |
| Agilium Mobile | Supervisao e consultas |
| Agilium Local Service | HIPOTESE: comunicacao com perifercos locais |

## Principio central

O novo sistema coexistira com o legado. Nenhuma tabela, campo ou regra sera removido sem aprovacao e teste.

## Separacao fisica

O projeto legado permanece em `C:\Agilium\fonte\Agilium Fuel`.

Os projetos novos foram separados em três raízes:

- Backend: `C:\Agilium.Backend`
- Frontend: `C:\Agilium.Frontend`
- Mobile: `C:\Agilium.Mobile`

Nenhum projeto .NET, Angular, MAUI, Docker Compose ou infraestrutura sera criado dentro da raiz Delphi.

## Evidencia inicial

FATO DO LEGADO:

- Manager e PDV sao executaveis Delphi independentes.
- Ambos usam DBExpress/TSQLConnection.
- Ambos compartilham unidades e bancos possivelmente.
- O PDV possui venda, caixa, NFC-e, gaveta e balanca.
- Compras, devolucoes e inventario existem no ecossistema.

REQUISITO NOVO:

- Dois frontends Angular.
- Duas APIs .NET independentes.
- Mobile MAUI.
- MySQL.
- Docker e Render.

HIPOTESE PENDENTE:

- Topologia unica ou distribuida do banco.
- Origem oficial por entidade.
- Necessidade final do Local Service.
