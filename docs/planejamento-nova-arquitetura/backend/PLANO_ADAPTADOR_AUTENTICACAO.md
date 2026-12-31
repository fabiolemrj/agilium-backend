# Plano do adaptador de autenticacao

## Estado atual

Implementado:

- As duas APIs possuem um `IAuthenticationService` compartilhado.
- O adaptador consulta `ca_usuarios`, `emp_auth`, perfil e tags em modo somente leitura.
- Senha MD5 e temporariamente comparada para compatibilidade.
- Connection strings ausentes ou invalidas retornam 503 sem expor stack trace.
- JWT e emitido somente depois da validacao completa.
- Validador puro de licenca implementado em `Agilium.Shared`;
- Build da solucao passou com 0 avisos/erros; 17 testes automatizados passaram.

Pendente:

- teste integrado com conta aprovada e connection string correta.

## Analise de licenciamento confirmada em 2026-12-24

### Fatos observados no legado

- `EmpresaPossuiLicencaValida` consulta a licenca associada a empresa e usa a data do servidor do banco, truncada para o dia.
- Para licenca ainda dentro da validade, o legado decodifica os campos K1-K7, valida serial/autorizacao, compara CNPJ, quantidade de PDVs e validade, decodifica K6 duas vezes e compara com MD5 de `IDLICENCA + IDEMPRESA + K1 + K2 + K3 + K4 + K5 + K7`.
- O MD5 de K6 e um checksum sem chave secreta; `PassCrypto.pas` aplica uma transformacao reversivel `mtXChange` com palavra-chave e alfabeto embutidos no fonte. A autorizacao do serial tambem e calculada localmente por digitos ponderados.
- Esses mecanismos verificam consistencia dos dados no formato legado, mas nao constituem assinatura digital nem provam que a licenca veio de uma autoridade confiavel. A compatibilidade depende tambem da codificacao de caracteres; nao basta reproduzir apenas a formula MD5.
- Depois da data K5, o legado permite login enquanto `DiasDeUso > 0`, por ate 30 dias, e bloqueia quando `DiasDeUso <= 0`. No caminho de licenca expirada, a verificacao do serial, CNPJ, PDVs e hash K6 nao e executada. Isso e comportamento confirmado, nao uma regra segura a ser copiada automaticamente.
- O login do Manager chama `ValidacaoPeriodicaLicenca` antes da validacao local. O login do PDV nao chama esse metodo e segue para a validacao local.
- A validacao periodica consulta um servico externo. Quando recebe sucesso, o legado exclui/reinsere licencas e atualiza `VALIDACAO_PERIODICA`; quando nao ha validacao recente, o Manager tolera ate 30 dias desde a ultima data registrada e depois bloqueia.
- A data de `VALIDACAO_PERIODICA` fica em `config(chave, valor, idempresa)`, no formato `dd/mm/yyyy`; a leitura e um SELECT filtrado por chave e empresa. O legado compara com a data local usando `ultimaValidacao > hoje - 30`.
- Portanto, executar a rotina periodica do Delphi a partir da API violaria o requisito de autenticacao somente leitura. O adaptador atual apenas verifica a existencia da linha e ainda nao realiza validacao criptografica; ele informa `ValidationEnabled=false` e `Valid=false`, portanto nao emite JWT.

Referencias: [untServicoLicenca.pas](../../../Servicos/untServicoLicenca.pas), [PassCrypto.pas](../../../Auxiliares/PassCrypto.pas), [untsenha.pas do Manager](../../../untsenha.pas), [untsenha.pas de Vendas](../../../Vendas/untsenha.pas) e [untsenha.pas do PDV](../../../PDV/untsenha.pas).

### Requisitos para o adaptador

- Validar localmente os campos e os checks de consistencia antes de considerar qualquer licenca valida, inclusive durante eventual carencia.
- Nao executar, copiar ou substituir automaticamente a rotina Delphi que altera `licenca` e configuracao.
- Distinguir licenca valida, carencia local, expiracao, dados invalidos e validacao periodica indisponivel; nao converter falha tecnica em sucesso.
- Manter regras distintas de Manager/PDV apenas se forem confirmadas como requisito de produto e cobertas por testes.

### Decisao de compatibilidade aprovada pelo usuario em 2026-12-24

- Preservar ate 30 dias de carencia apos K5 somente se a licenca passar por todas as verificacoes de consistencia do formato legado; licenca inconsistente ou malformada nao recebe carencia.
- No Manager, aceitar somente uma `VALIDACAO_PERIODICA` local com menos de 30 dias; apos a janela, bloquear ate que o processo autorizado renove a validacao.
- A API nao chamara o servico externo de licenciamento, nao renovara licencas e nao escrevera no banco.
- A regra periodica do Manager e independente da carencia K5; ambas as condicoes precisam permitir o login.
- O usuario escolheu compatibilidade com os checks legados e aceitou explicitamente o limite de confianca nos atores autorizados a escrever no banco.
- Nao descrever MD5/`mtXChange` como assinatura ou prova criptografica de autenticidade; o resultado deve ser tratado como verificacao de consistencia legada.

### Consequencias, riscos e verificacoes pendentes

- Renovacao de licenca continua sob o processo autorizado existente; a API somente le a data de validacao armazenada.
- O valor `VALIDACAO_PERIODICA` nao e assinado. A conta da API deve ser somente leitura e o acesso de escrita de outros atores ao registro precisa ser controlado/auditado.
- Sem assinatura emitida por uma autoridade confiavel, a API consegue validar compatibilidade e consistencia com o legado, mas nao elevar a garantia contra alteracao deliberada do banco.
- O modo escolhido nao protege contra alteracoes feitas por um ator com permissao de escrita no banco; essa limitacao deve constar na homologacao e no risco operacional.
- Implementar comparacao temporal nos limites (29, 30 e 31 dias), licenca valida, carencia integra, K5 expirada, K6/serial/CNPJ/PDV divergentes, config ausente/invalida e indisponibilidade do banco.
- Confirmar o comportamento com vetores sinteticos e homologacao aprovada; nao usar os valores reais de licenca ou CNPJ nos testes/documentacao.

### Roteiro de implementacao e aceite

Escopo autorizado: somente `C:\Agilium.Backend`; nao alterar `Agilium Fuel`, banco, rotinas de renovacao ou configuracoes Delphi.

1. Extrair a verificacao local para um componente puro no `Agilium.Shared`, separado de acesso a banco. Preservar transformacao `mtXChange`, serial/autorizacao, decodificacao dupla de K6 e concatenacao/MD5 exatamente; tratar erro de formato como licenca invalida, sem excecao que resulte em autenticacao.
2. Fazer o repositorio buscar por parametros a linha de licenca e dados da empresa necessarios a CNPJ. Para Manager, ler `config.valor` por `chave=VALIDACAO_PERIODICA` e `IDEMPRESA`. Ler a data do servidor para K5. Nenhum `INSERT`, `UPDATE`, `DELETE` ou chamada ao servico remoto.
3. Aplicar a decisao por aplicacao: ambos exigem checks locais completos; Manager exige tambem cache de validacao com menos de 30 dias; PDV nao exige essa chave, conforme fluxo legado observado. Uma falha de consulta ou data ausente/invalida bloqueia.
4. Calcular elegibilidade K5 somente depois de todos os checks de consistencia passarem. Em carencia, manter a janela aprovada de ate 30 dias; nao seguir o caminho legado que pula K6/CNPJ/serial quando K5 expirou. Definir explicitamente o fuso/relógio usado para `VALIDACAO_PERIODICA`, pois o legado usa `Now()` local.
5. Substituir no contrato interno o estado booleano insuficiente por um resultado distinguivel: valida, carencia, ausente, inconsistente, expirada e cache Manager vencido/ausente. Mapear bloqueios sem JWT e sem expor K-fields, CNPJ ou dados internos na resposta HTTP.
6. Manter a verificacao injetavel no serviço de login e preservar o fail-closed atual ate a conclusao de todos os testes.

Aceite automatizado minimo:

- vetores sinteticos de encode/decode e MD5 comparados com valores de referencia produzidos pelo legado;
- licenca valida, cada divergencia individual (CNPJ, PDV, validade, serial/autorizacao e K6) e campos nulos/malformados;
- K5 vencida com checks consistentes nos limites de 29/30/31 dias; K5 vencida com qualquer check inconsistente nunca recebe carencia;
- Manager com cache atual, cache no limite, cache antigo, ausente e malformado; PDV sem cache periodico;
- repositorio somente executa SELECT parametrizado para usuario de banco somente leitura;
- login retorna `LICENSE_VALIDATION_PENDING`/bloqueio controlado em falha, e so emite JWT nos casos aprovados;
- build da solucao, testes automatizados e teste operacional via Swagger sem imprimir credenciais ou claims sensiveis.

Levantamento ativo confirmado em 2026-12-24:

- Banco `happybirthday` e MySQL 5.7.28 consultados somente para metadados.
- `ca_usuarios` existe com `id_usuario`, `usuario`, `senha`, `ativo` e `id_perfil`.
- `senha` e `varchar(40)`, compatível com o MD5 legado.
- `ativo` e `varchar(1)`.
- `ca_perfis`, `ca_permissoes` e `ca_areas` existem no banco ativo.

Pendente:

- refresh token;
- protecao contra brute force;
- implementacao do validador de consistencia da licenca e leitura da validade periodica;
- segregacao de aplicacao entre Manager, PDV e Mobile.

## Regras confirmadas no legado

- A tabela legado de usuarios e `ca_usuarios`.
- A senha armazenada e comparada como MD5.
- Usuario precisa estar ativo.
- A senha inicial `123456` exige alteracao.
- Login exige empresa selecionada e autorizacao do usuario para essa empresa.
- A licenca local pertence a empresa e e validada pelo legado.
- O Manager executa validacao periodica online antes da validacao local; PDV nao chama essa rotina.
- Permissoes sao organizadas por perfil, area e `IDTAG`.
- Existe autorizacao temporaria por outro usuario.
- Existe combinacao administrativa deterministica de emergencia.

## Restricoes

- Nao aceitar a regra administrativa deterministica por API publica.
- Nao devolver a senha MD5 ou partes dela.
- Nao registrar senha em log, token ou telemetria.
- Nao alterar `ca_usuarios` sem aprovacao.
- Nao conceder uma permissao por ausencia de mapeamento.
- Nao preservar o MD5 como mecanismo final de autenticacao.

## Contrato proposto

O login continua recebendo aplicacao, usuario, senha e empresa.

O resultado deve distinguir:

- sucesso;
- usuario obrigatorio;
- senha obrigatoria;
- empresa obrigatoria;
- usuario ou senha invalidos;
- usuario inativo;
- usuario sem autorizacao na empresa;
- licenca bloqueada;
- troca de senha obrigatoria;
- erro temporario de dependencia.

O backend deve retornar usuario normalizado contendo:

- identificador legado;
- usuario;
- nome;
- empresa;
- perfil;
- aplicacao;
- permissoes por tag;
- indicacao de troca obrigatoria.

## Fases

### Fase 1 — Adaptador legado somente leitura

Objetivo: homologar autenticacao sem alterar o banco.

Implementar:

- consulta parametrizada a `ca_usuarios`;
- leitura do usuario ativo;
- comparacao de MD5 conforme o algoritmo legado confirmado;
- consulta da autorizacao do usuario para a empresa;
- validacao da licenca;
- carga do perfil;
- carga das permissoes por area/tag;
- JWT assinado para sessao web;
- revogacao ou expiracao curta;
- auditoria sem segredo.

A implementacao somente sera habilitada em homologacao depois da confirmacao do schema ativo.

### Fase 2 — Migracao gradual de senha

Objetivo: substituir MD5 sem desalocar usuarios.

Regras:

- adicionar coluna auxiliar opcional para hash moderno;
- nao reutilizar o campo legado sem aprovacao;
- no primeiro login valido, migrar o usuario para hash moderno;
- manter fallback legado apenas durante janela homologada;
- encerrar fallback apos cobertura e rollback definidos;
- reiniciar ou alterar senha apenas por fluxo aprovado.

Qualquer coluna nova, migration ou registro de auditoria exige:

- justificativa;
- impacto no Delphi;
- impacto nas duas APIs;
- script aditivo;
- rollback;
- teste em copia controlada.

### Fase 3 — Modernizacao

Objetivo: eliminar o adaptador MD5.

Implementar:

- hash moderno e resistente a ataques;
- MFA apenas quando aprovado;
- refresh de acesso curto;
- identidade centralizada apenas se aprovada;
- revogacao centralizada;
- segregacao por Manager, PDV e Mobile.

## Ordem de verificacao

1. Confirmar schema e nome real de `ca_usuarios`, perfil, empresa e permissoes.
2. Confirmar algoritmo e codificacao exata do MD5.
3. Confirmar licenca e autorizacao por empresa.
4. Confirmar perfil e heranca de permissao.
5. Confirmar tags obrigatorias por aplicacao.
6. Implementar leitura parametrizada.
7. Executar testes em copia homologada.
8. Habilitar JWT somente apos aprovacao.
9. Planejar migracao de hash.

## Estrategia de tokens

JWT deve conter claims minimas:

- subject com identificador interno;
- usuario;
- empresa;
- aplicacao;
- perfil;
- permissoes;
- expiracao;
- identificador da sessao.

Nao incluir senha, hash MD5, certificado ou dados fiscais.

O refresh somente sera definido apos decidir revogacao, armazenamento seguro e comportamento offline do Mobile.

## Testes obrigatorios

- usuario valido;
- usuario inexistente;
- usuario inativo;
- senha vazia;
- senha invalida;
- senha inicial;
- empresa invalida;
- usuario sem empresa;
- licenca valida;
- licenca expirada;
- periodo expirado;
- perfil sem permissao;
- permissao por area/tag;
- autorizacao por segundo usuario;
- acesso Manager bloqueado no PDV;
- acesso PDV bloqueado no Manager;
- Mobile sem permissao administrativa;
- timeout e indisponibilidade do banco;
- duas requisicoes concorrentes;
- auditoria sem exposicao de segredo.

## Criterio de conclusao

A adaptacao sera concluida somente quando:

- o login de homologacao cobrir todas as regras confirmadas;
- o resultado do backend for equivalente ao legado no acesso efetivo;
- a carencia aplicar todos os checks de consistencia legados e o cache do Manager seguir a janela aprovada;
- a limitacao dos checks MD5/mtXChange contra alteracoes feitas por escritores autorizados estiver documentada;
- o JWT tiver revogacao e expiracao;
- nao houver leitura ou gravacao insegura de senha;
- a coexistencia Delphi/API tiver rollback;
- o plano de migracao de hash tiver sido aprovado.

## Levantamento agregado confirmado em 2026-12-24

Sem listar usuarios, nomes, senhas ou dados pessoais:

- 10 usuarios cadastrados;
- 10 usuarios ativos;
- 3 perfis;
- 268 areas;
- 362 atribuicoes de permissao;
- 3 perfis possuem atribuicoes;
- todas as 268 areas possuem relacionamento valido com permissoes;
- todas as permissoes possuem perfil e area validos;
- nenhum usuario ativo esta sem perfil.

Decisao operacional:

- A carga inicial de autenticacao pode usar `ca_usuarios`, `ca_perfis`, `ca_permissoes` e `ca_areas`.
- A integridade minima de perfil ja foi confirmada no banco ativo.
- O backend deve carregar o conjunto completo de permissoes por perfil e validar `idtag`, nao somente a existencia de um perfil.
- A implementacao deve ser somente leitura antes da fase de migracao de senha.
- Nenhum dado agregado sera usado para conceder permissoes ausentes do banco legado.

Primeira fatia recomendada:

1. Criar credencial tecnica de banco somente leitura para a API.
2. Implementar repositorio legado em read-only de usuario, perfil, empresa e permissoes.
3. Manter MD5 temporariamente como adaptador de compatibilidade.
4. Emitir JWT curto somente depois de usuario ativo, empresa autorizada, licenca e tags validadas.
5. Executar homologacao com usuarios de teste aprovados.
6. Nao habilitar migracao de hash no mesmo ciclo da primeira homologacao.

## Pre-requisitos confirmados da homologacao

Levantamento agregado:

- 1 empresa encontrada no conjunto ativo.
- 9 usuarios possuem vinculacao em `emp_auth`.
- 9 usuarios distintos possuem autorizacao de empresa.
- 1 licenca cadastrada.
- A autorizacao legado usa `emp_auth(IDEMPRESA, IDUSUARIO)`.
- A licenca legado usa `licenca` vinculada a `empresa`.

Comportamento que o adaptador deve comparar:

- usuario ativo;
- empresa selecionada;
- autorizacao em `emp_auth`;
- licenca valida;
- validade configurada no K5 e carencia de ate 30 dias, sujeita a decisao de produto;
- CNPJ da empresa coerente com a licenca;
- quantidade de PDVs coerente;
- validade coerente;
- hash da licenca coerente;
- regra online do Manager, que nao pode ser executada pela API sem contrato aprovado e sem esclarecer as escritas feitas pelo legado;
- licenca local do PDV, que nao depende da rotina periodica no fluxo observado.

## Matriz de homologacao da primeira fatia

| Caso | Resultado legado esperado | Resultado da API esperado | Criterio |
|---|---|---|---|
| Usuario valido, empresa autorizada, licenca valida | Login permitido | Sucesso com JWT curto | 100% equivalente |
| Usuario valido, empresa nao autorizada | Login bloqueado | Empresa nao autorizada | Sem JWT |
| Usuario inativo | Login bloqueado | Usuario inativo | Sem JWT |
| Usuario inexistente | Login bloqueado | Credencial invalida | Sem detalhe interno |
| Senha vazia | Login bloqueado | Senha obrigatoria | Sem consulta inutil |
| Senha incorreta | Login bloqueado | Credencial invalida | Sem hash exposto |
| Senha `123456` | Tela exige troca | Troca obrigatoria | Sem JWT completo |
| Licenca ausente | Bloqueio | Licenca indisponivel | Sem JWT |
| Licenca expirada, ate 30 dias | Manager/PDV permitem acesso temporario; caminho legado nao valida K6/CNPJ/serial nessa ramificacao | Aceitar somente se todos os checks de consistencia legados forem validos; Manager tambem exige cache atual | Desvio aprovado; documentar limite de confianca |
| Licenca expirada, alem de 30 dias | Login bloqueado | Licenca expirada | Sem JWT |
| Manager sem validacao recente | Bloqueia apos 30 dias desde a ultima validacao | Bloquear apos janela; API nao chama a rotina mutavel do Delphi | Cache local somente leitura |
| Licenca CNPJ divergente | Licenca invalida | Licenca invalida | Sem bypass |
| Licenca PDV divergente | Licenca invalida | Licenca invalida | Sem bypass |
| Licenca validade/hash divergente | Licenca invalida | Licenca invalida | Sem bypass |
| Perfil sem tag | Operacao bloqueada | Permissao ausente | Sem JWT de operacao |
| Tag valida por perfil | Operacao permitida | Permissao presente | Claims/consulta equivalente |
| Perfil nao vinculado | Sem autorizacao funcional | Usuario sem perfil | Sem fallback administrativo |
| Banco indisponivel | Falha controlada pelo legado | Erro temporario | Sem sucesso seguro |
| Consulta concorrente | Estado consistente | Mesma decisao | Sem login duplicado |

## Bloqueios para emissao de JWT

- Nao emitir JWT antes da validacao de usuario ativo.
- Nao emitir JWT antes da selecao e autorizacao da empresa.
- Nao emitir JWT antes da decisao de licenca.
- Nao emitir JWT antes da carga do perfil e das tags.
- Nao emitir JWT com senha ou hash legado.
- Nao usar o admin deterministico em endpoint publico.
- Nao habilitar refresh antes de revogacao e armazenamento seguro definidos.

## Estado da implementacao em 2026-12-24

Implementado:

- repositorio legado em leitura parametrizada;
- consulta de usuario ativo em `ca_usuarios`;
- comparacao MD5 temporaria;
- consulta de autorizacao em `emp_auth`;
- consulta de perfil e tags;
- emissao JWT curta preparada nas duas APIs;
- configuracao por variavel de ambiente sem segredo no codigo;
- bloqueio quando licenca nao foi validada;
- validador local implementado para mtXChange, serial, CNPJ, PDV, K5, K6/MD5 e cache periódico;
- 17 testes unitarios focados aprovados na ultima verificacao;
- compilacao da solucao sem erros;
- smoke test de health check nas portas 5179 e 5154.

Nao habilitado:

- credencial tecnica dedicada somente leitura;
- emiticao real de JWT em homologacao;
- migracao de MD5;
- refresh token.

## Teste operacional seguro

O backend possui `test-manager-auth.ps1` na raiz `C:\Agilium.Backend`.

Antes do teste:

1. Definir `AGILIUM_TEST_MANAGER_PASSWORD` no mesmo terminal onde o script sera executado.
2. Iniciar a API Manager em homologacao.
3. Informar usuario aprovado e empresa autorizada.
4. Executar:

```powershell
Set-Location C:\Agilium.Backend
.\test-manager-auth.ps1 -UserName "fabio" -CompanyId 1
```

O script nao imprime senha nem token.

Resultado esperado em homologacao:

- `HEALTH_STATUS=200`;
- `LOGIN_STATUS=200` e `JWT_ISSUED=True` somente depois de implementar e aprovar a validacao completa da licenca e fornecer uma conta tecnica somente leitura.
- No estado atual, `LICENSE_VALIDATION_PENDING` e a resposta segura; ainda nao e um teste de login bem-sucedido.
