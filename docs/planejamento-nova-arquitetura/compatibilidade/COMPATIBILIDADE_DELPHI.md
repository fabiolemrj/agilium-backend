# Compatibilidade com Delphi

## Premissa

Agilium Manager Delphi e Agilium PDV Delphi continuam operacionais durante toda a modernizacao.

## Restricoes

- nao excluir tabelas;
- nao renomear campos;
- nao alterar tipos sem compatibilidade;
- nao alterar chaves;
- nao remover valores;
- nao executar migration destrutiva;
- nao mudar autenticacao sem aprovacao.

## Mudancas permitidas prioritariamente

- novos campos opcionais;
- novas tabelas auxiliares;
- novos indices;
- views complementares;
- novos contratos;
- novos logs;
- novas permissoes.

## Alteracao critica

Toda alteracao deve registrar:

1. justificativa;
2. estrutura atual;
3. estrutura proposta;
4. impacto no Delphi;
5. impacto nas APIs;
6. implantacao;
7. rollback;
8. testes.
