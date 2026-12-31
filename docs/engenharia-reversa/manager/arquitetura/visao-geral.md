# Agilium Manager — arquitetura

## Entrada

CONFIRMADO NO CODIGO:

- O projeto inicia em [agilium_manager.dpr](../../../agilium_manager.dpr).
- Em debug/configuracao, aceita o parametro `atualizaVersao`.
- Cria um semaforo global baseado em `gNomeApl`; uma segunda instancia mostra uma mensagem e encerra.
- Cria `Tmodprinc`, splash, `Tfrmprinc`, senha, alteracao de senha, captura, sobre e executa `Application.Run`.

Evidencias: [agilium_manager.dpr](../../../agilium_manager.dpr):181-230.

## DataModule central

CONFIRMADO NO CODIGO:

- [untmodprinc.pas](../../../untmodprinc.pas) concentra conexao DBExpress, email, HTTP, Excel, SSL, FastReport e listas de imagem.
- `Tmodprinc.DataModuleCreate` le `agilium_manager.ini` pelas chaves `host`, `banco`, `user` e `pass`.
- Configura `TSQLConnection.Params` com `HostName`, `Database`, `User_Name`, `Password`, `BlobSize`, locale e abre a conexao.
- `DataModuleDestroy` fecha a conexao.

Evidencias: [untmodprinc.pas](../../../untmodprinc.pas):1273-1361.

## Organizacao por unidades

O DPR referencia 167 unidades. A partir dos nomes, os modulos confirmam, por arquivo:

- Cadastros: empresas, fornecedores, clientes, funcionarios, produtos, unidades, grupos, marcas, departamentos, bombas/bicos.
- Processos: compras, estoque, inventario, perdas, vendas, caixa, turnos, devolucao, vales.
- Financeiro: plano de contas, contas a pagar/receber, categorias financeiras.
- Fiscal: NFC-e, NFe inutilizacao e mapper fiscal.
- Integracoes: Site Mercado, licenca, gaveta e NFC-e.
- Relatorios: FastReport/RB para vendas, estoque, caixa, fichas e etiquetas.

Evidencias: [agilium_manager.dpr](../../../agilium_manager.dpr):6-175.

## Camada de servicos

CONFIRMADO NO CODIGO:

Os arquivos em [Servicos](../../../Servicos/) encapsulam SQL e regras por dominio. Exemplos confirmados:

- `TServicoVenda`
- `TServicoCaixa`
- `TServicoProduto`
- `TServicoEstoque`
- `TServicoCompra`
- `TServicoInventario`
- `TServicoContasPagar`
- `TServicoContasReceber`
- `TServicoNFCe`
- `TServicoDevolucao`
- `TServicoPedido`
- `TServicoSiteMercado`

As classes usam `TSQLQuery`, `TSQLConnection`, SQL textual e funcoes globais como `ExecutaSQL`, `RetornaQuery` e `IniciarTransacao`.

## Inicializacao da base

O DataModule executa `atualizaBD`, e `Atualizar_Areas_e_Permissoes` cria/garante areas e permissoes administrativas. Isso indica uma inicializacao que modifica a base e nao apenas consulta.

PENDENTE DE INVESTIGACAO:

- Condicoes completas de chamada de `atualizaBD`.
- Controle de versao e migracoes.
- Compatibilidade efetiva com cada SGBD.

