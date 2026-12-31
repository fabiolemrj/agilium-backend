# Planejamento da nova plataforma Agilium

Este conjunto documenta a modernizacao planejada do Agilium sem implementar o novo sistema.

## Fonte principal

- [Engenharia reversa](../engenharia-reversa/README.md)
- [Status da engenharia reversa](../engenharia-reversa/STATUS_ANALISE.md)
- [Prompt do Agilium Solution Architect](../engenharia-reversa/agente-especializado/SOLUTION_ARCHITECT_PROMPT.md)

## Estrutura

- Visao geral e requisitos
- Arquitetura geral, Manager, PDV e Mobile
- Backend, frontend e banco
- Compatibilidade com Delphi
- Docker, Render e persistencia
- Integracoes
- Migracao, testes e rollback
- ADRs
- Status do planejamento

## Regra de seguranca

O legado Delphi deve continuar operando. Qualquer proposta sobre banco, autenticacao, estoque, caixa, venda, pagamento ou fiscal deve incluir impacto no Delphi e aprovacao.
