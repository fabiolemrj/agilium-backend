# Fluxo de trabalho do agente

## 1. Retomada

Ler:

1. `AGENT_GUIDE.md`
2. `README.md`
3. `STATUS_ANALISE.md`
4. Documento em andamento

## 2. Definicao do lote

Selecionar um lote pequeno:

- um modulo;
- um processo;
- uma integracao;
- uma entidade;
- uma tabela.

Evitar analisar todos os arquivos ao mesmo tempo.

## 3. Investigacao

Para cada fluxo:

- localizar entrada;
- rastrear evento;
- identificar metodos;
- seguir chamadas;
- encontrar SQL;
- identificar tabela;
- identificar transacao;
- identificar excecao;
- identificar dependencias externas.

## 4. Documentacao

Criar ou atualizar:

- arquitetura;
- modulo;
- regra;
- processo;
- banco;
- integracao;
- status.

## 5. Evidencia

Cada documento deve informar:

- Confirmado
- Hipotese
- Pendente
- arquivo
- classe
- metodo
- tabela

## 6. Validacao

Confrontar quando possivel:

- DPR x DPROJ;
- tela x servico;
- servico x SQL;
- Manager x PDV;
- venda x estoque;
- pedido x fiscal;
- DDL x uso no codigo.

## 7. Continuacao

Atualizar:

- estado do modulo;
- funcionalidades encontradas;
- regras documentadas;
- pendencias;
- proxima atividade.
