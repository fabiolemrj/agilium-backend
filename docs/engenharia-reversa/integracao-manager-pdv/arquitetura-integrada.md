# Arquitetura integrada Manager/PDV

## Confirmacoes

- Ambos sao executaveis VCL Windows independentes.
- Ambos carregam unidades comuns da raiz:
  - `globais`
  - `Tmodprinc`
  - `untServicoProduto`
  - `untServicoVenda`
  - `untServicoCaixa`
  - `untServicoEstoque`
  - `untServicoPdv`
  - modelos de venda
- Ambos configuram banco por INI em DataModuleCreate.
- Ambos possuem o mesmo DataModule central com componentes semelhantes.

Evidencias:
- [agilium_manager.dpr](../../../agilium_manager.dpr)
- [PDV/agilium_pdv.dpr](../../../PDV/agilium_pdv.dpr)

## Hipotese de compartilhamento

HIPOTESE — NECESSITA VALIDACAO:

Os dois projetos podem operar sobre o mesmo banco configurado em cada INI. Isso e consistente com o compartilhamento de tabelas e servicos, mas nao prova que as configuracoes atuais apontam para a mesma instancia.

## Fronteiras confirmadas

- Manager compartilha ou referencia telas de caixa/PDV do projeto PDV em seu DPR.
- PDV reutiliza unidades da raiz do Manager por caminho `..\`.
- A integracao fiscal, venda, caixa e estoque e principalmente via classes, banco e servicos compartilhados.

