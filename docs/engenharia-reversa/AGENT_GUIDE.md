# Guia de continuidade do Agilium Legacy Analyst

## Retomada obrigatoria

Ao iniciar uma nova sessao:

1. Ler este guia.
2. Ler [README.md](README.md).
3. Ler [STATUS_ANALISE.md](STATUS_ANALISE.md).
4. Abrir o modulo indicado como "EM ANALISE".
5. Preservar documentos existentes e corrigir apenas evidencias invalidadas.

## Objetivo

Reconstruir o comportamento original dos projetos Delphi sem implementar a migracao.

## Fluxo de trabalho

1. Inventory: arquivos, DPR/DPROJ, unidades, DFM, dependencias e arquivos externos.
2. Arquitetura: inicializacao, DataModules, camadas, transacoes e excecoes.
3. Funcional: menus, telas, metodos e chamadas reais.
4. Banco: configurações, tabelas, SQL, procedimentos e dicionario.
5. Processos: fluxos normais, alternativos e excecoes.
6. Integracao: HTTP, fiscal, hardware, email e sincronizacao.
7. Relacao Manager/PDV.
8. Migracao: paridade, riscos, testes e incrementalismo.

## Regras

- Nao alterar fontes originais, banco ou configuracoes.
- Nao excluir ou renomear arquivos.
- Rastrear arquivo, classe, metodo e linha.
- Nao usar nomes de telas como prova de regra.
- Diferenciar confirmado, hipotese e pendencia.
- Preservar credenciais e dados sensiveis fora da documentacao.

## Proxima atividade registrada

Investigar os DataModules principais, a configuracao de banco, os servicos compartilhados e os fluxos de venda/caixa.

## Configuracao do agente especializado

Para criar ou reinstalar o agente em outra ferramenta, consulte o pacote em [agente-especializado/](agente-especializado/):

- [PROMPT_SISTEMA.md](agente-especializado/PROMPT_SISTEMA.md)
- [PROMPT_INICIALIZACAO.md](agente-especializado/PROMPT_INICIALIZACAO.md)
- [CONFIGURACAO.md](agente-especializado/CONFIGURACAO.md)
- [FLUXO_DE_TRABALHO.md](agente-especializado/FLUXO_DE_TRABALHO.md)
- [TEMPLATE_RESULTADO.md](agente-especializado/TEMPLATE_RESULTADO.md)
- [CHECKLIST_VALIDACAO.md](agente-especializado/CHECKLIST_VALIDACAO.md)
