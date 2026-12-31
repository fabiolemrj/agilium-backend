# ADR-005 — Preservacao do controle de acesso Delphi

- Status: Aceito como diretriz; implementacao pendente
- Contexto: login, MD5, perfil, area, tag, empresa e licenca fazem parte do legado.
- Decisao: preservar o mecanismo Delphi durante a coexistencia e adicionar autenticacao moderna por um adaptador compativel.
- Decisao detalhada: o adaptador deve validar usuario ativo, senha legado temporariamente, empresa autorizada, licenca e permissoes por perfil/area/tag antes de emitir JWT.
- Restricao: nao migrar o MD5 como mecanismo final; nao aceitar administracao deterministica em endpoint publico; nao alterar senha legada sem aprovacao.
- Plano complementar: backend/PLANO_ADAPTADOR_AUTENTICACAO.md.
