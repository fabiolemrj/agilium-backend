# Estrategia de testes

## Camadas

- unitarios;
- integracao;
- compatibilidade;
- nao regressao;
- seguranca;
- desempenho;
- hardware;
- recuperacao.

## Fluxos criticos

- login;
- permissao;
- venda;
- pagamento;
- caixa;
- estoque;
- devolucao;
- compra;
- fiscal;
- pedidos;
- Site Mercado;
- operacoes simultaneas.

## Primeira homologacao — autenticacao

Antes da implementacao ou habilitacao do JWT:

- confirmar comparacao de MD5 somente em homologacao;
- confirmar usuario ativo;
- confirmar `emp_auth`;
- confirmar licenca e grace period;
- confirmar perfil;
- confirmar permissoes por area e tag;
- executar validacao com usuario de teste aprovado;
- registrar casos positivos e negativos sem dados pessoais;
- registrar rollback por feature flag;
- nao testar senha real em log, telemetria ou relatorio.
