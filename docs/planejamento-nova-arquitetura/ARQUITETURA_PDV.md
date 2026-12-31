# Arquitetura do Agilium PDV

## Aplicacoes

- Frontend: `agilium-pdv`
- Backend: `Agilium.PDV.API`
- Domain: `Agilium.PDV.Domain`
- Application: `Agilium.PDV.Application`
- Infrastructure: `Agilium.PDV.Infrastructure`

## Fluxos confirmados no legado

- abrir turno;
- abrir caixa;
- iniciar venda;
- lancar produtos;
- aplicar desconto/acrescimo;
- selecionar cliente;
- efetuar pagamento;
- persistir venda temporaria;
- efetivar venda;
- retirar estoque;
- emitir NFC-e;
- fechar caixa;
- imprimir comprovantes;
- cancelar venda.

## Perifericos

Confirmados ou parcialmente confirmados:

- gaveta;
- balanca serial;
- impressora;
- NFC-e fiscal;
- leitor por campo de entrada.

Nao confirmado:

- TEF/PINPAD;
- protocolo de impressao fiscal completo;
- uso real de cada equipamento.

O `Agilium Local Service` fica como alternativa arquitetural a validar.
