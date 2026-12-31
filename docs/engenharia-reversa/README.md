# Engenharia reversa — Agilium Fuel

Esta documentacao registra a engenharia reversa dos dois executaveis independentes do ecossistema Agilium Fuel: **Agilium Manager** e **Agilium PDV**.

## Status dos artefatos

| Documento | Estado |
|---|---|
| Inventario geral | PARCIALMENTE DOCUMENTADO |
| Manager | INVENTARIO E ARQUITETURA INICIAIS |
| PDV | INVENTARIO, ARQUITETURA E VENDA PARCIAIS |
| Integracao Manager/PDV | EM ANALISE |
| Banco de dados | DICIONARIO INICIAL |
| Processos | VENDA, CAIXA, TURNO, ESTOQUE, COMPRA E DEVOLUCAO PARCIAIS |
| Migracao | PREPARACAO INICIAL |
| Agente especializado | PACOTE DOCUMENTAL CRIADO |

## Convencoes

- **CONFIRMADO NO CODIGO**: evidencia direta encontrada em fonte, projeto ou configuracao.
- **HIPOTESE — NECESSITA VALIDACAO**: inferencia baseada em sinais ainda nao confrontados.
- **PENDENTE DE INVESTIGACAO**: sem evidencia suficiente.
- Nenhuma credencial deve ser registrada.

## Leitura recomendada

1. [AGENT_GUIDE.md](AGENT_GUIDE.md)
2. [STATUS_ANALISE.md](STATUS_ANALISE.md)
3. [inventario-geral.md](inventario-geral.md)
4. Documentacao independente de [Manager](manager/) e [PDV](pdv/)
5. [Integracao](integracao-manager-pdv/)
6. [Preparacao para migracao](migracao/)
7. [Auditoria da documentacao](auditoria-documentacao.md)

## Escopo confirmado

- Programa principal Manager: [agilium_manager.dpr](../../agilium_manager.dpr)
- Projeto Manager: [agilium_manager.dproj](../../agilium_manager.dproj)
- Programa principal PDV: [PDV/agilium_pdv.dpr](../../PDV/agilium_pdv.dpr)
- Projeto PDV: [PDV/agilium_pdv.dproj](../../PDV/agilium_pdv.dproj)

Os arquivos fonte nao foram alterados.
