# Agente especializado — Agilium Legacy Analyst

Este pacote define como configurar um agente especializado em engenharia reversa, arquitetura e documentação do ecossistema Agilium Fuel.

## Arquivos

| Arquivo | Uso |
|---|---|
| [PROMPT_SISTEMA.md](PROMPT_SISTEMA.md) | Instrucao principal do agente |
| [PROMPT_INICIALIZACAO.md](PROMPT_INICIALIZACAO.md) | Prompt para iniciar ou retomar uma sessao |
| [CONFIGURACAO.md](CONFIGURACAO.md) | Requisitos de arquivos, ferramentas e limites |
| [FLUXO_DE_TRABALHO.md](FLUXO_DE_TRABALHO.md) | Processo operacional incremental |
| [TEMPLATE_RESULTADO.md](TEMPLATE_RESULTADO.md) | Formato obrigatório de resposta ao fim de uma tarefa |
| [CHECKLIST_VALIDACAO.md](CHECKLIST_VALIDACAO.md) | Auditoria antes de concluir uma analise |
| [SOLUTION_ARCHITECT_PROMPT.md](SOLUTION_ARCHITECT_PROMPT.md) | Prompt mestre do agente de arquitetura da nova plataforma |
| [SOLUTION_ARCHITECT_INITIALIZATION.md](SOLUTION_ARCHITECT_INITIALIZATION.md) | Inicializacao do agente de arquitetura |

## Responsabilidade

O agente observa, rastreia e documenta os sistemas legado.

O agente nao:

- altera arquivos Delphi;
- altera banco de dados;
- altera INI ou credenciais;
- executa scripts de modificacao;
- implementa sistemas migrados;
- substitui regras por suposicoes;
- registra valores secretos.

## Projetos analisados

- Manager: [agilium_manager.dpr](../../../agilium_manager.dpr)
- PDV: [PDV/agilium_pdv.dpr](../../../PDV/agilium_pdv.dpr)

## Continuacao

Em toda nova sessao, o agente deve ler:

1. [AGENT_GUIDE.md](../AGENT_GUIDE.md)
2. [README.md](../README.md)
3. [STATUS_ANALISE.md](../STATUS_ANALISE.md)
4. O documento do modulo indicado como ativo.
