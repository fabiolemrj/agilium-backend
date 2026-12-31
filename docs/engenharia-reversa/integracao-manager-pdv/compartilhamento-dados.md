# Compartilhamento de dados

## Evidencia confirmada

- Os scripts em `bkpbd/script/` possuem entidades usadas por venda, caixa, estoque e cadastros.
- `TServicoVenda.InserirVenda` escreve diretamente em `venda`, `venda_item`, `venda_moeda` e `venda_espelho`.
- `TServicoVenda.EfetivarVendaTemporaria` retira estoque e altera status da venda temporaria.
- O PDV consulta caixa aberto, estoque, PDV e sequencial pelo `TServicoCaixa`.
- O Manager e o PDV referenciam os mesmos servicos da raiz, incluindo venda, caixa, estoque e NFC-e.

Evidencias:
- [untServicoVenda.pas](../../../Servicos/untServicoVenda.pas):509-703
- [untServicoVenda.pas](../../../Servicos/untServicoVenda.pas):328-370
- [untmodprinc.pas](../../../untmodprinc.pas):1273-1361
- [PDV/untmodprinc.pas](../../../PDV/untmodprinc.pas):345-432

## Entidades compartilhadas inferidas

HIPOTESE — NECESSITA VALIDACAO:

- Empresa
- Usuario/funcionario/perfil
- PDV/caixa
- Turno
- Produto/estoque
- Venda e seus itens/pagamentos
- Documento fiscal

A inferencia vem das units comuns e scripts, mas o banco efetivo nao foi aberto nesta analise.

## Dependencia de configuracao

Cada projeto usa uma INI propria:

- Manager: `agilium_manager.ini`
- PDV: `PDV/agilium_pdv.ini`

O compartilhamento depende das entradas apontarem para o mesmo servidor e banco. O conteudo sensivel nao sera registrado.
