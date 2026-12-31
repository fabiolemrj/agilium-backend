# PDV — turnos e caixa

## Abrir turno

CONFIRMADO NO CODIGO:

1. Impede abertura se ja existe turno sem data fim.
2. Gera ID.
3. Insere turno com empresa, usuario inicial, data, numero sequencial diario e hora inicial.
4. Atualiza `gDadosUsu` com numero, ID e data do turno.
5. Registra log.

O numero do turno e `MAX(NUTURNO) + 1` entre turnos da empresa no dia atual.

Evidencias:
- [untServicoTurno.pas](../../../Servicos/untServicoTurno.pas):37-63
- [untprinc.pas](../../../untprinc.pas):885-900

## Fechar turno

CONFIRMADO NO CODIGO:

- O turno nao pode fechar enquanto existir caixa aberto.
- O fechamento grava usuario final, hora final e observacao.
- A sessao atual limpa ID e numero do turno.

Evidencias:
- [untServicoTurno.pas](../../../Servicos/untServicoTurno.pas):87-111
- [untprinc.pas](../../../untprinc.pas):903-914

## Abrir caixa

CONFIRMADO NO CODIGO:

Pre-condicoes:

- Usuario associado a funcionario.
- Turno aberto.
- Usuario sem outro caixa aberto.
- Maquina associada a um PDV.

Configuracao:

- Pode usar o saldo de fechamento do ultimo caixa.
- Pode gerar suprimento inicial por configuracao.
- Gera sequencial de caixa e registra abertura com hora atual.

Evidencias:
- [untServicoCaixa.pas](../../../Servicos/untServicoCaixa.pas):64-147
- [PDV/untprinc.pas](../../../PDV/untprinc.pas):371-375

## Bloqueio por PDV

CONFIRMADO NO CODIGO:

Se o caixa aberto foi criado em outra maquina, o PDV atual bloqueia o uso do caixa e exige que o caixa seja usado no PDV original.

Evidencia: [PDV/untprinc.pas](../../../PDV/untprinc.pas):1049-1067.

## Sangria e suprimento

CONFIRMADO NO CODIGO:

- Sangria e suprimento geram `caixa_mov`.
- Movimentos possuem tipo, descricao e valor.
- Valor negativo e bloqueado na tela.
- Descricao e obrigatoria.
- Operacoes participam da transacao da tela.

Evidencias:
- [PDV/untMovCaixa.pas](../../../PDV/untMovCaixa.pas):55-88
- [untServicoCaixa.pas](../../../Servicos/untServicoCaixa.pas):397-420

## Fechar caixa

CONFIRMADO NO CODIGO:

1. Confirma que existe caixa aberto.
2. Permite ou solicita confirmacao de sangria final.
3. Atualiza status, hora e saldo final.
4. Agrupa pagamentos por moeda das vendas ativas.
5. Insere registros em `caixa_moeda`.

Evidencias:
- [PDV/untFecharCaixa.pas](../../../PDV/untFecharCaixa.pas):76-105
- [untServicoCaixa.pas](../../../Servicos/untServicoCaixa.pas):170-212

## Calculo de saldo

CONFIRMADO NO CODIGO:

`saldo = valor_abertura + vendas + suprimentos - sangrias`.

Evidencia: [untServicoCaixa.pas](../../../Servicos/untServicoCaixa.pas):339-350.
