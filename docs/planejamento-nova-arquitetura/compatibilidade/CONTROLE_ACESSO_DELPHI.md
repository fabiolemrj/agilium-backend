# Controle de acesso Delphi

## Fato confirmado

- usuarios ficam em `ca_usuarios`;
- a senha legado usa MD5;
- usuarios possuem perfil;
- permissoes sao organizadas em areas e tags;
- login verifica empresa e licenca;
- existe autorizacao por empresa.

## Restricoes para a nova plataforma

- nao migrar senha com descarte do mecanismo legado;
- nao dar acesso automatico entre Manager, PDV, Angular e Mobile;
- nao alterar o login Delphi sem aprovacao;
- preservar empresa, filial, perfil e operacao;
- planejar JWT/refresh somente como adaptacao compativel.
