# Manager — autenticacao e permissoes

## Login

CONFIRMADO NO CODIGO:

1. A tela valida usuario e senha em `ca_usuarios`.
2. A senha informada e convertida por `RetornaMD5` e comparada com a senha armazenada em MD5.
3. O usuario precisa estar ativo (`ATIVO = 'S'`).
4. O sistema carrega empresa, perfil, funcionario, endereco e turno atual.
5. Verifica licenca periodica e licenca valida da empresa.
6. Verifica se o usuario possui autorizacao para a empresa.
7. Senha padrao `123456` exige alteracao.
8. Apenas apos os controles abre a tela principal e registra logon.

Evidencias:
- [untsenha.pas](../../../../untsenha.pas):45-146
- [globais.pas](../../../../globais.pas):695-775

## Administrador de emergencia

CONFIRMADO NO CODIGO:

Existe uma combinacao especial de usuario `admin` e senha derivada da data atual (`senhapadrao` + `yyyymmdd`). Ela cria uma sessao com perfil administrativo.

Risco: a senha de emergencia e derivada por uma regra deterministica. Evidencia:
[untsenha.pas](../../../../untsenha.pas):135-146.

## Permissoes por area e tag

CONFIRMADO NO CODIGO:

- As permissoes sao organizadas em `ca_areas`.
- Cada operacao possui `IDTAG`.
- `VerificaPermissao(idtag)` conta correspondencias de `ca_permissoes` unidas a `ca_areas`, filtrando pelo perfil atual e por `IDTAG`; retorna permitido quando encontra ao menos uma linha. Essa consulta e uma concessao direta por perfil/tag e nao filtra empresa.
- `PodeExecutar(idtag)` chama `VerificaPermissao` quando `idtag >= 1000`. Ha telas que chamam `VerificaPermissao` diretamente.
- Quando nao ha permissao, a tela solicita autorizacao a outro usuario.
- A autorizacao por empresa e independente: consulta `emp_auth` pelos pares `IDUSUARIO`/`IDEMPRESA`.
- Tags observadas nas telas de usuarios e perfis: usuarios — inserir `1002`, excluir legado `1003`, editar `1004`, exportar `1009`, visualizar `1011`, autorizar empresas `2043`; perfis — inserir `1005`, excluir `1006`, editar `1007`, configurar permissoes `1008`, exportar `1010`.

Evidencia: [untsolicitapermissao.pas](../../../../untsolicitapermissao.pas):48-105.
Implementacao e telas:
- [globais.pas](../../../../globais.pas):960-980
- [untlstbase.pas](../../../../untlstbase.pas):428-572
- [untcadusuario.pas](../../../../untcadusuario.pas):133-135
- [untlstusuarios.dfm](../../../../untlstusuarios.dfm):13-57
- [untlstperfis.dfm](../../../../untlstperfis.dfm):13-51
- [untEmp_Auth.pas](../../../../untEmp_Auth.pas):79-108

O DataModule atualiza permissoes administrativas em `atualizaBD`, incluindo incluir, alterar, cancelar, visualizar e exportar.

PENDENTE:

- Confirmar se ha heranca, revogacao ou excecoes administrativas em outros caminhos alem da consulta direta de `VerificaPermissao`.
- Confirmar se os mesmos `IDTAG` e regras se aplicam igualmente ao Manager e ao PDV.
- Mapear cada tag para a politica de autorizacao server-side da nova API; as tags observadas nao definem sozinhas a politica nem o escopo por empresa.
