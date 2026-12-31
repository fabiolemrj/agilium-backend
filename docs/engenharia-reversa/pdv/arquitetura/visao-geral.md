# Agilium PDV — arquitetura

## Entrada

CONFIRMADO NO CODIGO:

- O executavel inicia em [PDV/agilium_pdv.dpr](../../../PDV/agilium_pdv.dpr).
- Usa VCL, semaforo de instancia unica e splash.
- Aceita `atualizaVersao`.
- Cria `Tmodprinc`, `Tfrmprinc`, senha, alteracao de senha, captura e sobre.

Evidencia: [PDV/agilium_pdv.dpr](../../../PDV/agilium_pdv.dpr):1-125.

## DataModule central

CONFIRMADO NO CODIGO:

- [PDV/untmodprinc.pas](../../../PDV/untmodprinc.pas) concentra conexao, SMTP, HTTP, Excel, FastReport e SSL.
- `DataModuleCreate` le `agilium_pdv.ini`.
- Tenta usar valores de usuario/senha da INI e cai em globais quando algum campo esta vazio.
- Configura e abre `TSQLConnection`.

Evidencia: [PDV/untmodprinc.pas](../../../PDV/untmodprinc.pas):345-432.

## Acoplamento com a raiz

O DPR do PDV reutiliza varias unidades da raiz do Manager por nomes relativos `..\`:

- globais
- classes de venda
- servicos de venda, caixa, estoque, produto, empresa, PDV, turno e NFC-e
- telas de funcionarios e licenciamento

Isso confirma dependencias de codigo-fonte, nao somente banco. Evidencia: [PDV/agilium_pdv.dpr](../../../PDV/agilium_pdv.dpr):6-112.

## Modulos proprios

- Venda
- Pagamento
- Cancelamento de item
- Consulta de produto/vendas
- Movimento de caixa
- Fechamento de caixa
- Acrescimo/desconto
- Selecionar cliente/entregador/PDV
- Pedidos e pre-venda
- Relatorios de cupom
- Gaveta e balanca

