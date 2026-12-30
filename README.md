# Agilium Backend

Repositório planejado para as APIs e serviços compartilhados da plataforma Agilium.

## Projetos

- Agilium.Manager.API
- Agilium.Manager.Application
- Agilium.Manager.Domain
- Agilium.Manager.Infrastructure
- Agilium.PDV.API
- Agilium.PDV.Application
- Agilium.PDV.Domain
- Agilium.PDV.Infrastructure
- Agilium.Shared

Esta raiz não contém fontes do Delphi.

## Stack

- .NET 9
- ASP.NET Core Web API
- Clean Architecture por domínio
- SQL/MySQL planejado na camada Infrastructure

## Solução

Abrir:

`Agilium.Backend.slnx`

## Projetos

| Projeto | Responsabilidade |
|---|---|
| Agilium.Manager.API | Endpoints HTTP do Manager |
| Agilium.Manager.Application | Casos de uso do Manager |
| Agilium.Manager.Domain | Entidades e regras do Manager |
| Agilium.Manager.Infrastructure | Persistência e integrações do Manager |
| Agilium.PDV.API | Endpoints HTTP do PDV |
| Agilium.PDV.Application | Casos de uso do PDV |
| Agilium.PDV.Domain | Entidades e regras do PDV |
| Agilium.PDV.Infrastructure | Persistência e integrações do PDV |
| Agilium.Shared | Contratos compartilhados não obrigatórios |

## Compilar

```powershell
cd C:\Agilium.Backend
dotnet build Agilium.Backend.slnx
```

## Estado atual

Fundação criada com .NET 9 e compilando em `net9.0`.

O adaptador de autenticacao legado esta implementado em modo somente leitura:

- consulta `ca_usuarios`;
- compara senha MD5 temporariamente;
- consulta `emp_auth`;
- consulta perfil e tags em `ca_perfis`, `ca_permissoes` e `ca_areas`;
- implementa o validador local de consistencia da licenca legado;
- bloqueia emissao de JWT até a homologacao da licenca com dados aprovados;
- exige variaveis de ambiente para conexao MySQL e chave JWT.

## Endpoints de fundação

### Manager

- `GET /api/v1/info`
- `GET /health/live`
- Porta HTTP local: `5179`

### PDV

- `GET /api/v1/info`
- `GET /health/live`
- Porta HTTP local: `5154`

Ambas as APIs foram iniciadas e validadas com HTTP 200 nos endpoints de saúde.

## Swagger UI

Em ambiente `Development`:

- Manager: `http://localhost:5179/swagger`
- PDV: `http://localhost:5154/swagger`

O documento OpenAPI do Swashbuckle fica em `/swagger/v1/swagger.json`.
O endpoint `POST /api/v1/auth/login` aparece na interface interativa.
O Swagger permanece desabilitado fora de Development.

Para iniciar a API Manager no terminal local com a conexao MySQL sem persistir
a senha em arquivos, executar `.\run-manager-local.ps1` e colar a connection
string completa no prompt oculto, por exemplo:

`Server=localhost;Port=3306;Database=happybirthday;User ID=<usuario somente leitura>;Password=<senha>`

Nao incluir aspas nem cercas Markdown. O script valida `Server` e `Database`
antes de iniciar. Sem conexao configurada, o login retorna
`503 AUTHENTICATION_NOT_CONFIGURED`; connection string invalida retorna
`503 DATABASE_CONNECTION_STRING_INVALID`.

## Autenticação

As duas APIs possuem o endpoint:

- `POST /api/v1/auth/login`

O login exige conexão MySQL, autorização da empresa e licença validada.

Ambas também expõem `GET /api/v1/auth/companies`, que lista as empresas
disponíveis para o seletor do login (mesma consulta do Manager: `empresa`,
com `displayName` e `companyId` como string para preservar Int64). Sem conexão
configurada responde `503 AUTHENTICATION_NOT_CONFIGURED`.

## Consulta de usuários, perfis e empresas (Manager, leitura)

Todos os endpoints abaixo exigem JWT com a permissão `TAG:1011` e usam
parâmetros SQL, sem DML:

- `GET /api/v1/users` — listagem paginada (`page`, `pageSize`) com busca
  (`search`) e filtros opcionais `active` (`true`/`false`) e `profileId`
  (inteiro positivo). Retorna ID textual, nome, usuário, e-mail, nome do perfil
  e situação, sem campos de senha/hash ou dados pessoais adicionais.
- `GET /api/v1/users/{userId}` — detalhe com a mesma projeção mínima; `400`
  para ID inválido e `404` para usuário inexistente.
- `GET /api/v1/profiles` — consulta de apoio com `profileId` textual,
  `description` e `userCount`, usada para o filtro de perfil da tela.
- `GET /api/v1/profiles/{profileId}/permissions` — árvore plana de áreas de
  `ca_areas` com `selected` calculado por `ca_permissoes` do perfil; retorna
  `400` para ID inválido e `404` para perfil inexistente.
- `GET /api/v1/users/{userId}/companies` — empresas (`IDEMPRESA`/`NMFANTASIA`)
  com indicador `authorized` via `EXISTS` em `emp_auth`; retorna `400` para ID
  inválido e `404` para usuário inexistente. Não seleciona colunas fiscais ou
  segredos de `empresa`.
- `GET /api/v1/companies` — empresas com `authorizedUserCount` (contagem em
  `emp_auth`), apenas `IDEMPRESA`/`NMFANTASIA`.
- `GET /api/v1/companies/{companyId}/users` — usuários autorizados da empresa
  (`userId` textual, `displayName`, `userName`, `active`); `400` para ID
  inválido e `404` para empresa inexistente.
- `GET /api/v1/payables` e `GET /api/v1/receivables` — contas a pagar/receber
  em leitura, com paginação (`page`, `pageSize`), busca, `status`
  (`pending`/`consolidated`/`all`) e período (`dueFrom`/`dueTo` para vencimento ou
  `paymentFrom`/`paymentTo` para pagamento, em `yyyy-MM-dd`), além do
  resumo (`totalAmount`, `overdueAmount`, `dueTodayAmount`,
  `consolidatedAmount`). Seguem a fórmula legada
  `VLCONTA + acréscimo − desconto` (`VLACRESC` em pagar, `VLACRES` em receber).
  Valor inválido retorna `400`; falha de banco retorna
  `503 FINANCE_DIRECTORY_UNAVAILABLE`. A lista é escopada pela empresa do JWT
  (`c.IDEMPRESA = @companyId`, como o `CampoEmpresaPadrao` legado) e ordenada
  como no legado: `DTVENC DESC`, parceiro, `PARCINI` e id. Cada item expõe
  `installment`, `totalInstallments` (contagem do grupo `IDCONTAPAI`), `baseAmount`,
  `discountAmount`, `additionAmount`, `totalAmount`, `createdDate` e `parentId`.

Falhas de banco retornam `503` com código de erro, sem detalhes de conexão.
Sem connection string legada configurada, os endpoints de diretório retornam
`503 LEGACY_DATABASE_UNAVAILABLE` (nunca `500`).

## Usuários (Manager, escrita)

Escrita entregue em código para `ca_usuarios` (edição e situação; nenhuma execução
de homologação foi feita contra o banco real):

- `PUT /api/v1/users/{userId}` — exige `TAG:1004`. Corpo
  `{ "displayName", "userName", "email", "profileId" }`; grava apenas
  `nome`, `usuario`, `email` e `id_perfil`. Valida nome (obrigatório, até 50),
  usuário (obrigatório, até 20, sem espaços), e-mail opcional (até 100, com `@`)
  e perfil existente em `ca_perfis`. Responde `200 { "id": "..." }`.
- `POST /api/v1/users/{userId}/deactivate` e `POST /api/v1/users/{userId}/activate`
  — exigem `TAG:1003`. Gravam `ativo = 'N'` ou `'S'`; respondem
  `200 { "id": "...", "active": true|false }`.

Nenhum comando seleciona ou altera `senha`, CPF, endereço, nascimento ou foto, e
não existe `DELETE` (a aplicação nova apenas desativa usuários). Não há `POST`
de criação de usuário nem fluxo de senha; ambos continuam bloqueados.

Erros: `400` para payload inválido ou perfil inexistente
(`errors.profileId`), `404 USER_NOT_FOUND`, `409 USER_NAME_ALREADY_EXISTS`
(duplicidade também tratada pela violação de chave única `1062`),
`400 USER_REFERENCE_MISSING` (FK 1452), `409 USER_IN_USE` (FK 1451) e
`503 USER_WRITE_UNAVAILABLE` em falha de banco (inclusive quando a conta
configurada é somente leitura).

Diferença proposital em relação ao legado: `untcadusuario.pas` só verificava
duplicidade de `usuario` na inclusão; a API verifica também na edição. O
legado não expunha comando de reativação; a API separa `activate` e
`deactivate`.

Aviso: a escrita em `ca_usuarios` continua condicionada aos gates de
propriedade de escrita na coexistência com o Delphi, conta técnica de privilégio
mínimo e revisão de integridade.

## Perfis e permissões (Manager, escrita)

Manutenção de `ca_perfis` e `ca_permissoes` (mesma ressalva: em código, sem
homologação contra o banco real):

- `POST /api/v1/profiles` — exige `TAG:1005`. Corpo `{ "description": "..." }`
  (obrigatória, até 50 caracteres); responde `201 { "id": "..." }`. A nova linha
  usa o auto-incremento de `ca_perfis` (o legado MySQL também só informava
  `descricao`).
- `PUT /api/v1/profiles/{profileId}` — exige `TAG:1007`. Renomeia a descrição;
  responde `200 { "id": "...", "description": "..." }`. Duplicidade (inclusive
  chave única `1062`) retorna `409 PROFILE_DESCRIPTION_ALREADY_EXISTS`; renomear
  para o próprio nome atual é aceito.
- `DELETE /api/v1/profiles/{profileId}` — exige `TAG:1006`. Exclusão em
  transação que remove `ca_permissoes` do perfil antes de `ca_perfis`; responde
  `204`. Bloqueia perfil com usuários associados (`409 PROFILE_IN_USE`) e o
  perfil Administrador (`409 PROFILE_PROTECTED`).
- `PUT /api/v1/profiles/{profileId}/permissions` — exige `TAG:1008`. Corpo
  `{ "areaIds": ["..."] }`; substitui o conjunto do perfil em transação única
  (`DELETE` + `INSERT` em `ca_permissoes`) e valida que todas as áreas existem
  em `ca_areas`. Responde
  `200 { "profileId", "selectedCount", "allAreasSelected" }`.

Perfil Administrador: é protegido quando `id_perfil = 1` ou `descricao` é
`ADMINISTRADOR` (ignorando caixa e espaços). Não pode ser renomeado nem
excluído (`409 PROFILE_PROTECTED`) e, na gravação de permissões, recebe todas
as áreas de `ca_areas` (`allAreasSelected = true`), como no legado
(`untcadpermissao.pas` marcava todos os itens do perfil Administrador).

Erros: `400` de validação, `400` em área inexistente (`errors.areaIds`, FK
1452), `400` em valor longo (1406), `404 PROFILE_NOT_FOUND`, `409
PROFILE_PROTECTED`, `409 PROFILE_IN_USE` (FK 1451), `409
PROFILE_DESCRIPTION_ALREADY_EXISTS` e `503 PROFILE_WRITE_UNAVAILABLE`.

Diferenças propositais em relação ao legado: descrição normalizada com `Trim()`;
o legado verificava duplicidade inclusive contra o próprio registro na
renomeação; a seleção de áreas é gravada exatamente como marcada (o legado
inseria também nós-pai em estado parcial).

A leitura (`GET /api/v1/profiles`, `GET /api/v1/profiles/{id}/permissions`)
continua na política interina `TAG:1011`.

## Autorização por empresa (Manager, escrita)

Substituição das autorizações em `emp_auth` (em código, sem homologação contra o
banco real):

- `PUT /api/v1/users/{userId}/companies` — exige `TAG:2043` (tag do botão
  "Autorizar Empresas" em `untlstusuarios.dfm`). Corpo
  `{ "companyIds": ["..."] }`; substitui o conjunto do usuário em transação
  única (`DELETE FROM emp_auth WHERE IDUSUARIO = @userId` + `INSERT`), valida
  que o usuário existe (`404 USER_NOT_FOUND`) e que todas as empresas existem em
  `empresa` (`400` em `errors.companyIds`). Responde
  `200 { "userId", "authorizedCount", "allCompaniesAuthorized" }`.

Regra legada reproduzida (`untEmp_Auth.pas`): quando o login (`usuario`) do
usuário-alvo é `ADMIN` (ignorando caixa e espaços), a gravação força todas as
empresas de `empresa` (`allCompaniesAuthorized = true`).

Diferenças propositais em relação ao legado: substituição sempre transacional;
lista vazia revoga todas as autorizações (o legado, com o grid vazio, não
apagava nada); entradas duplicadas são deduplicadas. O `InsereLog` textual da
autorização não foi reproduzido (auditoria pendente).

Política de empresa pelo ator: por paridade com o legado, qualquer usuário com
`TAG:2043` pode autorizar qualquer empresa existente (sem restrição à empresa
do JWT e sem bloqueio de auto-revogação); decisão pendente de confirmação.

Erros: `400` validação/empresa inexistente (FK 1452), `404 USER_NOT_FOUND`,
`409 USER_COMPANY_IN_USE` (FK 1451), `409 USER_COMPANY_WRITE_CONFLICT` (1062) e
`503 USER_COMPANY_WRITE_UNAVAILABLE`.

A leitura (`GET /api/v1/users/{userId}/companies`) continua na política
interina `TAG:1011`.

## PDV — status do operador (leitura)

- `GET /api/v1/pdv/operator/status` — exige JWT com `application = PDV` e ao
  menos uma das tags legadas do módulo PDV (`TAG:2134` Turnos, `2135` Abrir
  Turno, `2136` Fechar Turno, `2137` Caixas, `2138` Abrir Caixa, `2139` Fechar
  Caixa). Usa `company_id` e `sub` do JWT. Retorna:
  - `funcId` — `funcionario.IDFUNC` vinculado a `IDUSUARIO` (nulo se não houver);
  - `turn` — turno aberto em `turno` (`DTHRFIM IS NULL`): `turnId`, `number`,
    `turnDate` (`yyyy-MM-dd`), `openedAt` (`yyyy-MM-dd HH:mm:ss`),
    `openedByUserId`;
  - `cash` — caixa aberto do operador em `caixa` (`IDEMPRESA`, `IDFUNC`,
    `(STCAIXA = 1) OR (DTHRFECH IS NULL)`): `cashId`, `turnId`, `pdvId`,
    `funcId`, `number`, `status`, `openedAt`, `openingAmount`, `salesTotal`
    (`venda.VLTOTAL` com `STVENDA = 1`), `suppliesTotal` (`caixa_mov` `TPMOV = 2`),
    `withdrawalsTotal` (`caixa_mov` `TPMOV = 1`) e `balance` =
    `abertura + vendas + suprimentos − sangrias` (arredondado em 2 casas, como
    `untServicoCaixa.getSaldoCaixa`).

Sem `company_id`/`sub` válidos retorna `403 ACTOR_NOT_IDENTIFIED`; falha de
banco retorna `503 PDV_STATUS_UNAVAILABLE`; sem connection string legada retorna
`503 LEGACY_DATABASE_UNAVAILABLE`. Todas as consultas são `SELECT`
parametrizados. Abertura/fechamento de turno e caixa (escrita) e o frontend
`agilium-pdv` ainda não foram implementados; as colunas usadas foram inferidas
do legado e ainda não foram confrontadas com o schema ativo.

## PDV — escrita de turno e caixa

Endpoints transacionais que reproduzem `untServicoTurno.pas`,
`untServicoCaixa.pas`, `untFecharCaixa.pas`, `untFecharTurno.pas` e
`untMovCaixa.pas` (em código, sem homologação contra o banco real). Exigem JWT
com `application = PDV` e a tag exata indicada; ator sem `company_id`/`sub`
retorna `403 ACTOR_NOT_IDENTIFIED`.

- `POST /api/v1/pdv/turno/abrir` — `TAG:2135`. Bloqueia se já existe turno
  aberto da empresa (`DTHRFIM IS NULL` → `409 TURN_ALREADY_OPEN`). Gera
  `IDTURNO` com `UUID_SHORT()`, `NUTURNO = MAX(NUTURNO)+1` do dia/empresa
  (`DTTURNO = CURDATE()`), `DTTURNO`/`DTHRINI = NOW()` e `IDUSUARIOINI` do JWT.
  Responde `201` com `turnId`, `number`, `turnDate`, `openedAt`,
  `openedByUserId`.
- `POST /api/v1/pdv/turno/fechar` — `TAG:2136`. Corpo opcional
  `{ "observations": "..." }` (até 255 caracteres). Bloqueia sem turno aberto
  (`409 TURN_NOT_OPEN`) e com caixa aberto no turno (`409 TURN_HAS_OPEN_CASH`);
  grava `IDUSUARIOFIM`, `DTHRFIM = NOW()` e `DSOBS`. Responde `200`
  `{ turnId, number }`.
- `POST /api/v1/pdv/caixa/abrir` — `TAG:2138`. Corpo
  `{ "machineName": "..." }` (obrigatório, até 100 caracteres; resolve o PDV em
  `pdv.NMMAQUINA`). Pré-condições: operador vinculado a `funcionario`
  (`409 OPERATOR_NOT_LINKED_TO_EMPLOYEE`), turno aberto (`409 TURN_NOT_OPEN`),
  sem caixa aberto do funcionário (`409 CASH_ALREADY_OPEN`), máquina associada a
  PDV (`409 PDV_NOT_ASSOCIATED`). Valor de abertura pela config
  `CAIXA_TPABERTURA` (`1` = saldo de fechamento do último caixa do funcionário,
  negativo vira 0); `SQCAIXA` sequencial por empresa em `seq`
  (`CHAVE = 'CAIXA'`, `FOR UPDATE`); insere `caixa` (`STCAIXA = 1`,
  `DTHRABT = NOW()`, `VLABT`) e, se `CAIXA_VLSUPRIMENTO` > 0, gera suprimento
  inicial (`TPMOV = 2`, descrição `CAIXA_DSSUPRIMENTO`, `STMOV = 1`). Responde
  `201` com `cashId`, `turnId`, `pdvId`, `funcId`, `number`, `openingAmount`,
  `openingSupply`.
- `POST /api/v1/pdv/caixa/fechar` — `TAG:2139`. Corpo
  `{ "finalWithdrawalAmount", "finalWithdrawalDescription", "machineName" }`
  (todos opcionais; `finalWithdrawalAmount` > 0 gera sangria final com descrição
  truncada em 50 caracteres, como `Copy(edMsg.Text, 1, 50)`; `machineName`
  valida o PDV do caixa). Bloqueia sem caixa aberto (`409 CASH_NOT_OPEN`), se
  houver pedidos pendentes (`409 CASH_HAS_PENDING_ORDERS` com `pendingOrders`,
  `STPEDIDO NOT IN (0, 2, 4)`) e se o caixa estiver em outra máquina
  (`409 CASH_OPENED_ON_ANOTHER_MACHINE` com `openMachineName`). Calcula
  `VLFECH = abertura + vendas + suprimentos − sangrias`, grava `STCAIXA = 0`,
  `DTHRFECH = NOW()`, `VLFECH`, agrupa `venda_moeda` (`VLPAGO − VLTROCO`) por
  moeda das vendas ativas e insere `caixa_moeda`. Responde `200`
  `{ cashId, closingAmount }`.
- `POST /api/v1/pdv/caixa/sangria` (`TAG:2140`) e
  `POST /api/v1/pdv/caixa/suprimento` (`TAG:2141`) — corpo
  `{ "amount", "description", "machineName" }`; valor > 0 e descrição
  obrigatória (até 255 caracteres); exige caixa aberto do operador
  (`409 CASH_NOT_OPEN`) e valida `machineName` quando informado; insere
  `caixa_mov` (`TPMOV` 1 sangria / 2 suprimento, `STMOV = 1`). Responde `201`
  com `movementId`, `cashId`, `type` (`withdrawal`/`supply`), `amount`.

Erros: `400` de validação (`machineName`, `observations`, `amount`,
`description`), `400 PDV_SHIFT_REFERENCE_MISSING` (FK 1452), `409`
  (motivos acima, `PDV_SHIFT_CONFLICT`/`PDV_SHIFT_IN_USE`),
  `503 PDV_SHIFT_WRITE_UNAVAILABLE` em falha de banco e
  `503 LEGACY_DATABASE_UNAVAILABLE` sem connection string.

Diferenças propositais em relação ao legado: cada operação roda em transação
única (o legado abria/commitaria transações em pontos separados); o
`InsereLog` textual não foi reproduzido. As colunas usadas foram inferidas do
legado e ainda não foram confrontadas com o schema ativo; nenhuma escrita foi
executada no banco real.

## PDV — venda (frente de loja)

Implementado em código, sem homologação contra o banco real. Referências:
`PDV/untVenda.pas` (itens, acréscimo/desconto, finalização),
`PDV/untPagamento.pas` (formas, troco, NSU, parcelas, vale),
`PDV/untCancelarVenda.pas`, `Servicos/untServicoVenda.pas`
(`InserirVendaTmp`, `EfetivarVendaTemporaria`, `ExcluirVendaTemporaria`,
`CancelarVenda`, `gerarSqVenda`), `Servicos/untServicoEstoque.pas`
(`RealizarRetiradaEstoque`), `Servicos/untServicoVale.pas`
(`UtilizarValePorVenda`, `AtivarValePorCancelamentoVenda`) e os modelos
`TVenda`/`TVendaItem`/`TVendaMoeda`. Todas as rotas exigem JWT com
`application = PDV`; o ator vem de `sub` (`usuario`) e `company_id`.

- `GET /api/v1/pdv/venda/lookups` (qualquer das tags de venda `TAG:2143` ou
  `TAG:2144`) — moedas ativas da empresa (`moeda.STMOEDA = 1`, ordem
  `DSMOEDA`, como `CarregarMoedas`), `negativeStockAllowed`
  (`ESTOQUE_PERMITENEGATIVO = 'S'`) e `fiscalEmissionRequired`
  (`PDV_PREVENDA <> 'S'` e `PREVENDA_ATIVO <> '1'`, ou seja, o ramo do legado
  que exige NFC-e antes de efetivar). Cada moeda traz `currencyId`, `code`,
  `name`, `type` (`TPMOEDA`), `allowsChange` (`STTROCO = 1`), `shortcut`
  (`TECLA_ATALHO`), `buttonColor` (`COR_BOTAO`) e `fontColor` (`COR_FONTE`).
  As cores legadas são convertidas para hexadecimal CSS com a mesma tabela do
  Manager (`clGreen` → `#008000`, `$00BBGGRR` → `#RRGGBB`, por exemplo
  `$000066FF` → `#ff6600` e `$00CC99FF` → `#ff99cc`), com padrões `#f0f0f0` e
  `#000000` quando ausentes ou inválidas.
- `GET /api/v1/pdv/venda/produtos?q=` (qualquer das tags `TAG:2143`/`TAG:2144`) —
  pesquisa de produtos ativos da empresa para o lançamento da venda (até 20
  resultados): casa `produto.CDPRODUTO`, `produto.IDPRODUTO` (quando `q` é
  numérico), `prod_barra.CDBARRA` ou `produto.NMPRODUTO LIKE`, priorizando a
  correspondência exata, e devolve `productId`, `code`, `name`, `productType`,
  `typeLabel`, `unit`, `price` (`NUPRECO`), `averageCost`, `stockQuantity`
  (soma de `estoque_prod` no estoque do PDV do caixa aberto do operador, `0` se
  não houver caixa) e os percentuais IBPT. Para combos
  (`produto.CTPRODUTO = '3'`) inclui `components` de `prod_composicao`. `q`
  vazio devolve `[]`; acima de 50 caracteres, `400`.
- `GET /api/v1/pdv/venda/clientes?q=` (qualquer das tags `TAG:2143`/`TAG:2144`) —
  pesquisa de clientes ativos (`cliente.STCLIENTE = 1`): casa `CDCLIENTE`,
  `NMCLIENTE LIKE`, `clientepf.NUCPF` ou `clientepj.NUCNPJ`; até 20 resultados
  com `customerId`, `code`, `name` e `document` (`NUCPF` ou `NUCNPJ`).
- `GET /api/v1/pdv/venda/vale?code=` (qualquer das tags `TAG:2143`/`TAG:2144`) —
  localiza o vale da empresa por `vale.CDBARRA` ou `vale.CDVALE`, como
  `untServicoVale.getIDVALE`; devolve `voucherId`, `code`, `barcode`, `type`
  (`TPVALE`), `status` (`STVALE`) e `value` (`VLVALE`); `404 VOUCHER_NOT_FOUND`
  quando não existe.
- `GET /api/v1/pdv/venda/{saleId}` (qualquer das tags `TAG:2143`/`TAG:2144`) —
  `200` com o cabeçalho da venda (`SQVENDA`, caixa, data/hora, cliente,
  `NUCPFCNPJ`, `VLVENDA`/`VLACRES`/`VLDESC`/`VLTOTAL`, `STVENDA`, `STEMISSAO`,
  `TPDOC`, observação), `items` (`venda_item` + `produto`, ordem `SQITEM`) e
  `payments` (`venda_moeda` + `moeda`). Escopo pela empresa do JWT via
  `caixa.IDEMPRESA`; `404 SALE_NOT_FOUND` fora do escopo ou inexistente.
- `GET /api/v1/pdv/venda/numero/{number}` (qualquer das tags
  `TAG:2143`/`TAG:2144`) — consulta pelo **número sequencial da venda
  (`SQVENDA`) dentro do caixa aberto do operador do JWT**, como a lista de
  `untConsultarVendas.pas` (`WHERE v.IDCAIXA = @cashId ORDER BY v.SQVENDA`):
  localiza o caixa aberto pelo usuário (`caixa.STCAIXA = 1 OR caixa.DTHRFECH IS
  NULL`, `funcionario.IDUSUARIO = sub`, empresa do JWT), busca a venda por
  `SQVENDA` naquele caixa e devolve o mesmo detalhe de `GET /{saleId}`.
  `409 CASH_NOT_OPEN` quando o operador não tem caixa aberto, `404
  SALE_NOT_FOUND` com `number` quando o sequencial não existe no caixa e `400`
  para número menor ou igual a zero.
- `POST /api/v1/pdv/venda` (`TAG:2143`, "Vendas"/Finalizar no `untVenda.dfm`) —
  conclui a venda reproduzindo o ramo sem emissão fiscal do legado
  (`PDV_PREVENDA = 'S'` ou `PREVENDA_ATIVO = '1'`): grava `tmp_venda`,
  `tmp_venda_item`, `tmp_venda_moeda`, `tmp_venda_espelho` e em seguida
  `INSERT INTO venda|venda_item|venda_espelho|venda_moeda SELECT ... FROM
  tmp_*`, lança a retirada de estoque, marca os vales usados
  (`STVALE = 2`) e apaga as temporárias. Corpo:
  `{ "customerId", "customerDocument", "observations", "increase", "discount",
  "mirror", "machineName", "items": [{ "productId", "quantity" }],
  "payments": [{ "currencyId", "amount", "nsu", "installments", "voucherId" }] }`.
  Regras reproduzidas: caixa aberto do operador
  (`caixa.STCAIXA = 1 OR DTHRFECH IS NULL`) com `INNER JOIN funcionario` por
  `IDUSUARIO = sub` e `FOR UPDATE`; `IDESTOQUE` do PDV do caixa; numeração
  `(MAX(SQVENDA) + 1)` do caixa; preço unitário de `produto.NUPRECO`
  (combos com `produto.CTPRODUTO = '3'` expandidos por `prod_composicao` com
  `PC.NUPRECO` e `quantidade × PC.NUQTD`, como `LancarItem`); `VLITEM =
  VLUNIT × NUQTD` arredondado em 2 casas; acréscimo no primeiro item e
  desconto distribuído como `DistribuirAcresDesc` (primeiro item leva o saldo
  se menor que o `VLITEM`, senão `VLITEM − 0,01` e o resto segue);
  `VLVENDA`/`VLACRES`/`VLDESC`/`VLTOTAL` = `VLVENDA + VLACRES − VLDESC`;
  totais IBPT por item como `untVenda`; `TPDOC = 1`, `STEMISSAO = 0`,
  `TPORIGEM = 1` (direta); pagamento exige soma >= total, bloqueia troco quando
  as formas sem troco já quitam a venda e distribui `VLTROCO` na primeira forma
  que permite troco consumindo o valor pago, como o `btngravarClick`;
  `NSU` só para cartões (débito/crédito), `NUPARCELAS` só para crédito
  (`TPMOEDA = 3`); vale exige `IDVALE` ativo da empresa e usa `VLVALE` quando o
  valor não é informado. Responde `201`
  `{ saleId, number, total, change }`.
- `POST /api/v1/pdv/venda/{saleId}/cancelar` (`TAG:2144`) — corpo
  `{ "reason" }` com pelo menos 15 caracteres (até 500), como
  `untCancelarVenda.pas`. Exige `venda.STVENDA = 1` e `caixa.STCAIXA = 1`
  (`409 SALE_NOT_CANCELLABLE` caso contrário), mesma mensagem de base do
  `INSVND003`; sem documento em `venda_fiscal` grava `STVENDA = 0`,
  `STEMISSAO = 3`, insere `venda_cancel` (`DSMOTIVO` = justificativa,
  `DSPROTOCOLO`/`DSXML` vazios) e reativa os vales (`STVALE = 1`). Venda com
  `venda_fiscal` retorna `409 SALE_HAS_FISCAL_DOCUMENT` com
  `fiscalDocumentType`: o cancelamento de NFC-e depende do ACBR e não foi
  implementado. Responde `200` `{ saleId, number, status: "cancelled" }`.

Erros: `403` sem a tag exata (ou `403 ACTOR_NOT_IDENTIFIED` sem
`sub`/`company_id`), `403 INCREASE_NOT_ALLOWED`/`DISCOUNT_NOT_ALLOWED` quando
acréscimo/desconto é enviado sem `TAG:2148`/`TAG:2149` (permissões dos botões
do `untPagamento.dfm`), `400` de validação e `409` com
`CASH_NOT_OPEN`, `CASH_OPENED_ON_ANOTHER_MACHINE`, `PDV_WITHOUT_STOCK`,
`FISCAL_EMISSION_REQUIRED`, `CUSTOMER_NOT_FOUND`, `PRODUCT_NOT_FOUND`,
`PRODUCT_INACTIVE`, `INSUFFICIENT_STOCK` (`productId`, `productName`,
`availableQuantity`), `CURRENCY_NOT_FOUND`, `CURRENCY_INACTIVE`,
`VOUCHER_NOT_FOUND`, `VOUCHER_NOT_ACTIVE`, `INSUFFICIENT_PAYMENT`,
`CHANGE_NOT_ALLOWED`; `503 PDV_SALE_UNAVAILABLE` em falha de banco. Nas
pesquisas, `400` de validação em `q`/`code` (tamanho) e, no vale,
`404 VOUCHER_NOT_FOUND`.

Divergências e limitações conhecidas: a NFC-e não é emitida (no ramo fiscal o
legado emitiria antes de efetivar; aqui a venda é recusada com
`FISCAL_EMISSION_REQUIRED`); o cancelamento de venda com documento fiscal
depende da integração ACBR/NFC-e; a venda é uma única transação
`ReadCommitted` (legado abria e commitava as temporárias antes da NFC-e); o
espelho `DSESPELHO` é opcional (o legado exigia espelho não vazio na
efetivação); o preço vem sempre do produto, sem edição de preço; a verificação
de estoque negativo (`ESTOQUE_PERMITENEGATIVO <> 'S'`) bloqueia quando a
quantidade vendida excede a disponível (o legado bloqueava também quando o
saldo resultante ficava igual a zero, `<= 0`), soma as linhas do mesmo produto
e roda na conclusão (o legado checava item a item no lançamento); produtos
inativos retornam `PRODUCT_INACTIVE` em vez de "produto não localizado"; combo
sem composição é tratado como item simples; descrição de retirada usa `nº` e é
truncada em 250 caracteres; a recursão de composição multiplica a quantidade
por nível (o legado só considerava um nível); `DTHRVENDA` usa `NOW()` na
gravação; `NMUSUARIO` do `estoquehst` vem do `unique_name` do JWT truncado em
50 caracteres; a devolução de produtos ao estoque no cancelamento segue o
`TODO` do legado e não é feita. Assinaturas NFC-e, gaveta, balança, impressão
e o frontend `agilium-pdv` (raiz Angular ainda vazia) permanecem pendentes.

### PDV — configurações (somente leitura)

- `GET /api/v1/pdv/configuracoes?machine={NMMAQUINA}` (`TAG:1015`,
  "Configurações do Sistema" no `untprinc.dfm`/`UntConfig.dfm`) — devolve as
  configurações da empresa (tabela `config`, `CHAVE`/`VALOR`) **somente para
  leitura**: a PDV API não expõe nenhum `POST`/`PUT`/`PATCH`/`DELETE` de
  configurações. Resposta `{ companyId, groups: [{ id, title, description,
  items: [{ key, label, description, kind, value, displayValue, isSecret,
  isSet }] }] }`, com os grupos `pdv`, `pre-venda`, `caixa`, `fiscal`,
  `entrega`, `email` e `certificado` definidos em `PdvSettingsCatalog` e, quando
  `machine` é informado, o grupo `machine` com o cadastro de `pdv`
  (`CDPDV`, `DSPDV`, `STPDV`, `NMIMPRESSORA`, `DSPORTAIMPRESSORA`, `STGAVETA`,
  `DSCAMINHO_CERT` e a balança `CDMODELOBAL`/`DSPORTABAL`/`NUBAUDRATEBAL`/
  `NUDATABITBAL`/`CDPARITYBAL`/`CDSERIALSTOPBITBAL`/`CDHANDSHAKEBAL`).
  Formatação em `PdvSettingsFormatter`: `S`/`N` e `0`/`1` em `Sim`/`Não`,
  `CAIXA_TPABERTURA` (`1` saldo anterior, `2` saldo zerado), `NFCE_AMBIENTE`
  (`1` produção, `2` homologação), `TXENTREGA_FORMA` (`1` valor fixo, `2` por
  km), `STPDV` (`1` ativo, `0` inativo); valor ausente sai como `—`.
  **E-mail e certificado digital não expõem nenhum dado**: o grupo `email` tem
  apenas `MAIL_STATUS` e o grupo `certificado` apenas `CERTIFICADO_STATUS`
  (tipo `status`), calculados por `PdvSettingDefinition.StatusKeys` — qualquer
  um de `MAIL_SMTP`/`MAIL_EMAIL`/`MAIL_USUARIO` (e-mail) ou
  `CERTIFICADO_CAMINHO`/`CERTIFICADO_SENHA`/`MONITOR_ARQUIVO_CERTIFICADO`/
  `MONITOR_SENHA_CERTIFICADO` (certificado) preenchido resulta em
  `displayValue = Configurado`; caso contrário `Não configurado`;
  `value` é sempre `null`. No grupo `machine`, `DSCAMINHO_CERT` também é
  apenas `Configurado`/`Não configurado` (o caminho do PFX não é devolvido).
  Nenhuma chave de senha ou de servidor de e-mail/certificado está no catálogo,
  e o `SELECT` de `pdv` não lê colunas de senha. Erros: `403` sem `TAG:1015`
  (ou `ACTOR_NOT_IDENTIFIED`), `400` para `machine` com mais de 100 caracteres,
  `503 PDV_SETTINGS_UNAVAILABLE` em falha de banco e
  `503 LEGACY_DATABASE_UNAVAILABLE` sem connection string. Testes em
  `Agilium.Pdv.Tests/PdvSettingsApiTests.cs` (`71` testes no projeto).

## Contas a pagar e receber (Manager, CRUD)

Escrita entregue para `contas_pagar` e `contas_receber`:

- `GET /api/v1/payables/lookups` e `GET /api/v1/receivables/lookups` — listas de
  apoio para os selects do formulário, já filtradas por tipo de conta: em
  contas a pagar retorna apenas fornecedores e em contas a receber apenas
  clientes (`parties`), junto de `categories` e `accounts`. Exigem `TAG:1011`.
  O antigo `GET /api/v1/finance/lookups`, que devolvia fornecedores e clientes
  juntos, foi removido.
- `GET /api/v1/payables/{id}` e `GET /api/v1/receivables/{id}` — detalhe usado
  na edição (`partyId`, `description`, `baseAmount`, `discountAmount`,
  `additionAmount`, `accountPlanId`, `categoryId`, `dueDate`, `installment`,
  `status`, `kind`, `companyId`, `notes`, `invoiceNumber`, `invoiceDate`).
- `POST /api/v1/payables` e `POST /api/v1/receivables` — cria a conta com
  `UUID_SHORT()` como ID, `IDCONTAPAI = ID`, `STCONTA = 1`, `PARCINI = 1`,
  `DTCAD = CURDATE()`, `IDEMPRESA` e `IDUSUARIO` extraídos do JWT (`company_id`
  e `sub`); responde `201` com `Location`.
- `PUT /api/v1/payables/{id}` e `PUT /api/v1/receivables/{id}` — altera a conta
  prevista; responde `200` com `{ "id": "..." }`.
- `DELETE /api/v1/payables/{id}` e `DELETE /api/v1/receivables/{id}` — exclui a
  conta prevista; responde `204`.
- `POST /api/v1/payables/{id}/consolidate` e `POST /api/v1/receivables/{id}/consolidate`
  — consolida a conta (`DTPAG = CURDATE()`, `STCONTA = 2`) e, quando há plano de
  contas, grava o lançamento em `planoconta_lanc` (`IDLANC = UUID_SHORT()`,
  `DTCAD`/`DTREF = CURDATE()`, `NUANOMESREF = yyyymm`, `DSLANC = DESCR`,
  `VLLANC = VLCONTA − VLDESC + VLACRESC|VLACRES`, `TPLANC` 1 pagar / 2 receber,
  `STLANC = 1`) e recalcula `planoconta_saldo` da árvore `CDCONTA LIKE`;
  responde `200` com `{ id, status, paymentDate, accountingEntryId }`. Tudo em
  transação.
- `POST /api/v1/payables/{id}/reopen` e `POST /api/v1/receivables/{id}/reopen`
  — desconsolida (`DTPAG`/`IDLANC` nulos, `STCONTA = 1`), remove o lançamento em
  `planoconta_lanc` e recalcula o saldo. A conta é limpa antes de remover o
  lançamento porque `contas_pagar.IDLANC`/`contas_receber.IDLANC` referenciam
  `planoconta_lanc` (o legado apagava o lançamento primeiro e esbarrava na FK).
- `POST /api/v1/payables/{id}/installments` e
  `POST /api/v1/receivables/{id}/installments` — corpo `{ "installments": n }`
  (`1` a `60`); cria `n` novas parcelas copiando os valores (o legado não divide
  o valor entre as parcelas), `PARCINI` sequencial, `DTVENC` acrescido de um mês
  por parcela, `DTNF` copiado do original (o legado gravava `DTVENC` nesse
  campo), `DTCAD = NOW()` e `IDUSUARIO` do JWT; responde `201` com
  `{ parentId, created, totalInstallments }`. Exige que a linha seja a raiz do
  grupo (`409 FINANCE_INSTALLMENT_NOT_ROOT`) e que nenhuma parcela esteja
  consolidada (`409 FINANCE_INSTALLMENT_LOCKED`).

Políticas por operação (tags legadas do módulo, validadas no servidor):
pagar `TAG:2080` (incluir), `TAG:2083` (alterar), `TAG:2081` (excluir),
`TAG:2085` (consolidar/desconsolidar) e `TAG:2086` (parcelar);
receber `TAG:2088`, `TAG:2091`, `TAG:2089`, `TAG:2093` (consolidar/desconsolidar)
e `TAG:2094` (parcelar).

Erros: `400` para payload inválido ou referência inexistente
(`FINANCE_REFERENCE_MISSING`, FK 1452), `403 ACTOR_NOT_IDENTIFIED` quando o JWT
não traz usuário/empresa, `404 FINANCE_ENTRY_NOT_FOUND`, `409
FINANCE_ENTRY_CONSOLIDATED` ao alterar ou excluir conta consolidada
(`STCONTA = 2`), `409 FINANCE_ENTRY_ALREADY_CONSOLIDATED` ao consolidar de novo,
`409 FINANCE_ENTRY_NOT_CONSOLIDATED` ao desconsolidar uma prevista, `409
FINANCE_INSTALLMENT_NOT_ROOT`, `409 FINANCE_INSTALLMENT_LOCKED`, `409
FINANCE_ENTRY_IN_USE` (FK 1451) e `503 FINANCE_WRITE_UNAVAILABLE` em falha de
banco.

Diferença proposital em relação ao legado: o Delphi bloqueava apenas a exclusão
de conta consolidada (`PodeExcluir`), mas permitia editá-la; a API bloqueia
alteração e exclusão de consolidadas. Consolidação/desconsolidação e
parcelamento seguem o comportamento legado com duas correções: a ordem
conta → lançamento na desconsolidação (por causa da FK) e o recálculo de saldo
também em contas a receber.

Aviso de segurança: a conta MySQL configurada em `appsettings.Development.json`
possui privilégios administrativos. Antes de qualquer homologação de escrita,
configure uma conta técnica com privilégio mínimo nas tabelas do módulo.

## Produtos (Manager, cadastros)

Implementado sem homologação com o legado (escrita bloqueada até os gates de
coexistência). Referências: `untServicoProduto.pas`, `untcadProduto.pas`,
`untLstProduto.pas` e tags `2056`/`2057`/`2058`/`2059`/`2061` do DFM.

Leitura (exige `TAG:1011`):

- `GET /api/v1/products` — paginação (`page`, `pageSize` até 100), filtros
  `search` (nome, código `CDPRODUTO` ou código de barras em `prod_barra`),
  `status` (`0` inativo, `1` ativo, `2` pendente) e `groupId`. Retorna
  `totalCount`, `page`, `pageSize` e itens com id textual, código, nome,
  classificação, tipo, unidades, preço, quantidade mínima, status, NCM, CEST e
  nomes de grupo/subgrupo/departamento/marca. Escopo por empresa do JWT.
  **Ordem de exibição (requisito novo, 2026-12-27):** `IDPRODUTO DESC` (mais
  recente primeiro), com desempate por `CDPRODUTO DESC`. `produto` não possui
  coluna de data de cadastro no schema ativo (confirmado em `INFORMATION_SCHEMA`),
  então a ordem de cadastro é derivada da ordem de geração do `IDPRODUTO`
  (`uuid_short()`, o mesmo `GerarUUID` do legado), que é monotônica. O legado
  ordenava por `CDPRODUTO` crescente (`untLstProduto.ConfigPesq`); a inversão é
  uma diferença proposital. Uma data de cadastro real exigiria nova coluna/tabela
  aprovada pelo DBA (`produto` não pode ser alterada durante a coexistência).
- `GET /api/v1/products/{productId}` — detalhe com relação de unidades, campos
  fiscais de IBPT (`PCIBPTFED/EST/MUN/IMP`), impostos (`DSICMS_CST`/`PCICMS_ALIQ`/
  `PCICMS_REDUCBC`, `PCICMSST_ALIQ`/`PCICMSST_MVA`/`PCICMSST_REDUCBC`, `DSIPI_CST`/
  `PCIPI_ALIQ`, `DSPIS_CST`/`PCPIS_ALIQ`, `DSCOFINS_CST`/`PCCOFINS_ALIQ`), CFOP da
  venda (`NUCFOP`) e origem do produto (`STORIGEMPROD`, `0` nacional,
  `1` estrangeira importação direta, `2` estrangeira adquirida no Brasil, como em
  `DefinirComboSTOrigemProd`), último preço de compra (`VLULTIMACOMPRA`), custo
  médio (`VLCUSTOMEDIO`) e códigos de barras; `400` para id inválido,
  `404 PRODUCT_NOT_FOUND` para produto inexistente ou de outra empresa.
- `GET /api/v1/products/lookups` — devolve as listas de apoio do cadastro:
  - `units`: unidades ativas de `unidade` (`NMSIGLA` como valor gravado em
    `UNCOMPRA`/`UNVENDA` e `DSSIGLA` como descrição), na mesma consulta do legado
    (`RetornaQueryUnidade`: `WHERE STATIVO = 1 ORDER BY DSSIGLA`);
  - `taxRegime`: `CRT` da empresa do JWT (`SELECT CRT FROM empresa WHERE
    IDEMPRESA = @companyId`), usado para escolher a lista de ICMS como no legado;
  - `cst`: códigos de `cst` (`CST`, `DESCR` ordenados por `CST`) para IPI, PIS,
    COFINS e ICMS no Regime Normal (`CRT = 3`);
  - `csosn`: códigos de `csosn` (`CST`, `DESCR` ordenados por `CST`) para ICMS
    quando a empresa não é Regime Normal (`CRT` diferente de 3, inclusive
    ausente), conforme `untcadProduto.pas`/`untServicoEmpresa.getCRT`;
  - `departments`: departamentos ativos da empresa em `prod_departamento`
    (`IDDEP`, `NMDEP`), como em `RetornaQueryDepartamento`
    (`WHERE IDEMPRESA = @companyId AND STDEP = 1 ORDER BY NMDEP`);
  - `brands`: marcas ativas da empresa em `prod_marca` (`IDMARCA`, `NMMARCA`),
    como em `RetornaQueryMarca` (`WHERE IDEMPRESA = @companyId AND STMARCA = 1
    ORDER BY NMMARCA`);
  - `cfopSales`: CFOPs de saída de `cfop` (`CDCFOP`, `DSCFOP`), como em
    `DefinirComboCFOPSaidaDB` (`WHERE TPCFOP = 'S' ORDER BY CDCFOP`).
  Falha de banco retorna `503 PRODUCT_DIRECTORY_UNAVAILABLE`. A escrita de produto
  continua aceitando qualquer sigla de até 5 caracteres, qualquer CST/CSOSN de
  até 5 caracteres e qualquer CFOP de 1 a 9999 (não há FK em `produto`), como no
  legado, onde a restrição vinha apenas das combos.

Escrita (cada rota com a tag exata da operação):

- `POST /api/v1/products` — exige `TAG:2057`; responde `201` com `{ "id": "..." }`.
  Campos: `name` (até 50), `classification` (`1` simples, `2` composto,
  `3` combo, `4` insumo; padrão `1`), `type` (`1` combustível, `2` mercadoria,
  `3` serviço; padrão `2`), `purchaseUnit`/`saleUnit` (até 5), `relation`,
  `price`, `minQuantity`, `ncm`/`cest`/`sefaz`/`anp`/`serviceCode` (até 20;
  NCM/CEST gravados só com dígitos, como no legado), `volume` (até 20),
  `status` (`0`/`1`/`2`; padrão `1`), `stockReturns` (`0`/`1`; padrão `1`),
  `scale` (`0`/`1`; padrão `0`), `groupId`/`subGroupId`/`departmentId`/`brandId`
  (ids textuais), `ibptFederal`/`ibptState`/`ibptMunicipal`/`ibptImported`
  (0 a 100), `icmsCst`/`ipiCst`/`pisCst`/`cofinsCst` (até 5 caracteres), as
  alíquotas/reduções `icmsRate`, `icmsReduction`, `icmsStRate`, `icmsStMva`,
  `icmsStReduction`, `ipiRate`, `pisRate`, `cofinsRate` (0 a 100, gravadas com
  2 casas), `averageCost` (custo médio, `VLCUSTOMEDIO`, >= 0),
  `nuCfop` (`NUCFOP`, CFOP da venda de 1 a 9999 ou nulo) e `storageOrigin`
  (`STORIGEMPROD`, `0`/`1`/`2`; padrão `0`). `IDPRODUTO = UUID_SHORT()`,
  `CDPRODUTO` sequencial formatado `D6` e preço/quantidade mínima padrão `0`.
  `VLULTIMACOMPRA` (último valor de compra) **não** é gravado pela API: no legado
  o campo é somente leitura (`dbVlUltimaCompra` com `ReadOnly = True`) e é
  atualizado pelos movimentos de compra/estoque.
- `PUT /api/v1/products/{productId}` — exige `TAG:2059`; substitui os campos
  enviados mantendo `status`, `stockReturns` e `scale` atuais quando omitidos;
  responde `200` com `{ "id": "..." }`. Quando o preço muda na terceira casa
  decimal, grava histórico em `prod_preco` (`USUARIO` do JWT, preço novo e
  anterior, `DTPROD_PRECO = NOW()`), reproduzindo `GravarHstPrecoProd`.
  Também grava `VLCUSTOMEDIO`, `NUCFOP` e `STORIGEMPROD`, mas nunca
  `VLULTIMACOMPRA` (somente leitura, como no legado).
- `DELETE /api/v1/products/{productId}` — exige `TAG:2058`; exclusão física com
  filtro por empresa (`produto`, `prod_barra`, `prod_preco`), respondendo `204`.
  O legado (`ExecutaExclusao`) apagava sem checar dependências; a API responde
  `409 PRODUCT_IN_USE` quando o produto tem vínculo (estoque, composição,
  movimento, item de compra/venda, código de barras ou foto — as FKs de
  `prod_barra`/`prod_foto` não têm cascata). Diferença proposital registrada.

Códigos de barras (`prod_barra` — `IDPROD_BARRA`, `IDPRODUTO`, `CDBARRA`
varchar(50); schema validado em leitura). Referências: `untLstProduto` (aba
"Códigos de Barra": grade, `edtCdBarra` + "Adicionar", exclusão com confirmação
por `IDPROD_BARRA`), `untServicoProduto.InsereCodigoDeBarras` e
`gAgilium.ExisteCdBarra`:

- `GET /api/v1/products/{productId}/barcodes` (leitura, `TAG:1011`) — lista
  `[{ id, code }]` do produto ordenada por `CDBARRA` (mesma ordenação de
  `qryBarra` legado); `404 PRODUCT_NOT_FOUND` para produto inexistente ou de
  outra empresa.
- `POST /api/v1/products/{productId}/barcodes` — exige `TAG:2059` (ver
  diferença abaixo); corpo `{ "code": "..." }` (aparado, obrigatório, até 50
  caracteres). Responde `201` com `{ "id": "..." }` (`IDPROD_BARRA =
  UUID_SHORT()`). Duplicidade: `409 BARCODE_IN_USE` quando o código já existe em
  **produto ativo** (`STPRODUTO = 1`), sem filtro de empresa, reproduzindo
  `ExisteCdBarra`; produtos inativos aceitam códigos repetidos, como no legado
  (não há índice único em `CDBARRA`).
- `DELETE /api/v1/products/{productId}/barcodes/{barcodeId}` — exige `TAG:2059`;
  `DELETE FROM prod_barra WHERE IDPROD_BARRA = @barcodeId AND IDPRODUTO =
  @productId` (escopo pela empresa do JWT via produto); `204`, `404
  BARCODE_NOT_FOUND` quando o par não existe e `404 PRODUCT_NOT_FOUND` quando o
  produto não é da empresa.
- Diferença proposital: no legado (`untLstProduto.btnAdicionarCdBarraClick` /
  `gridBarraKeyDown`) a aba de códigos de barras não chamava `PodeExecutar`; a
  API exige a tag de alteração de produto (`TAG:2059`) nas escritas, mantendo a
  leitura na política interina `TAG:1011`. O `InsereLog` legado não é
  reproduzido (como nas demais fatias).

Fotos (`prod_foto` — `IDPROD_FOTO` bigint PK, `IDPRODUTO`, `DSFOTO` mediumtext,
`DTHRCADFOTO` datetime, `FOTO` mediumblob; schema validado em leitura).
Referências: `untcadProduto` (`qryFoto`: `SELECT * FROM prod_foto WHERE
IDPRODUTO = :ID ORDER BY DSFOTO`; `cdsFotoAfterInsert` com `GerarUUID()`,
`Now()` em `DTHRCADFOTO`; `btnNovaFotoClick`, `btnRemoverFotoClick`,
`imgFotoDblClick` que substitui a imagem; `ExibirFotoDoProduto` carrega o blob
como `TJPEGImage`):

- `GET /api/v1/products/{productId}/photos` (leitura) — metadados
  `[{ id, description, createdAt }]` ordenados por `DSFOTO` (sem os bytes);
  `404 PRODUCT_NOT_FOUND` fora da empresa.
- `GET /api/v1/products/{productId}/photos/{photoId}/content` (leitura) —
  devolve os bytes da imagem com `Content-Type: image/jpeg` e
  `Cache-Control: no-store`; `404 PHOTO_NOT_FOUND` quando a foto não existe (ou
  não tem imagem) e `404 PRODUCT_NOT_FOUND` para produto inexistente/outra
  empresa.
- `POST /api/v1/products/{productId}/photos` — exige `TAG:2059`; corpo
  `{ "description": "..." | null, "contentBase64": "..." }`. `contentBase64`
  obrigatório: base64 puro ou data URL `data:image/jpeg;base64,...`, decodificado
  até **5 MB** e validado como **JPEG** (`FF D8 FF`). `description` aparada, até
  **255** caracteres (vazia vira `NULL`). Grava `IDPROD_FOTO = UUID_SHORT()`,
  `DTHRCADFOTO = NOW()` e `FOTO = bytes`; responde `201` com `{ "id": "..." }`.
  Limite de 5 MB e de 255 caracteres na descrição são regras novas da API (o
  legado não limitava; `DSFOTO` é `mediumtext` e `FOTO` é `mediumblob`).
  Apenas JPEG é aceito porque o legado exibe a foto com `TJPEGImage`
  (`ExibirFotoDoProduto`) — outro formato quebraria a tela Delphi na
  coexistência.
- `PUT /api/v1/products/{productId}/photos/{photoId}` — exige `TAG:2059`; corpo
  `{ "description"?: "...", "contentBase64"?: "..." }`. `description` presente
  altera a legenda (string vazia limpa para `NULL`); `contentBase64` presente
  substitui a imagem (mesmas validações). É preciso informar ao menos um dos
  dois (`400` caso contrário, já que `null` significa "não alterar"); responde
  `200` com `{ "id": "..." }`; `404 PHOTO_NOT_FOUND`/`PRODUCT_NOT_FOUND`.
- `DELETE /api/v1/products/{productId}/photos/{photoId}` — exige `TAG:2059`;
  exclusão física com filtro por produto; `204`, `404 PHOTO_NOT_FOUND` e
  `404 PRODUCT_NOT_FOUND`.
- Diferença proposital (fotos): no legado as fotos eram editadas apenas dentro
  do cadastro (`untcadProduto`, tag de alteração do cadastro); aqui ficam
  disponíveis a partir da lista de produtos com a tag `TAG:2059`, e a escrita
  exige a mesma tag. Erros `400` de validação de imagem usam o campo
  `contentBase64`.

Sublistas de consulta do produto (somente leitura, `TAG:1011`, escopo pela
empresa do JWT via `produto`). Reproduzem as abas de detalhe de
`untLstProduto`:

- `GET /api/v1/products/{productId}/stock-movements` — histórico de movimentação
  de estoque (`estoquehst` com `INNER JOIN estoque` para o nome do estoque,
  como em `qryEstoqueHST`: `WHERE HST.IDPRODUTO = :ID ORDER BY HST.DTHRHST
  DESC`). Retorna `[{ id, movedAt, userName, type, description, quantity,
  stockName }]`; `type` = `TPHST` (`1` Entrada, `2` Saída, `3` Transferência,
  conforme `TServicoEstoque.tpHSTToStr`) e `quantity` = `QTDHST`. Apenas leitura:
  a escrita de movimentação pertence à fatia de Estoque.
- `GET /api/v1/products/{productId}/price-history` — histórico de preços de
  `prod_preco` (`qryPreco`: `WHERE PP.IDPRODUTO = :idprod ORDER BY DTPROD_PRECO
  DESC`), retornando `[{ id, userName, newPrice, oldPrice, changedAt }]`
  (`USUARIO`, `NUPRECO_NEW`, `NUPRECO_OLD`, `DTPROD_PRECO`).
- `GET /api/v1/products/{productId}/client-prices` — preços diferenciados por
  cliente (`cli_preco` com `INNER JOIN cliente`, como em `qryCliPreco`:
  `WHERE IDPRODUTO = :ID ORDER BY C.NMCLIENTE`), retornando `[{ id, clientId,
  clientName, differenceType, valueType, value, userName, createdAt }]`:
  `differenceType` = `TPDIFERENCA` (`1` Desconto, `2` Acréscimo) e `valueType`
  = `TPVALOR` (`1` Percentual, `2` Valor), conforme `TpDiferencaToStr`/
  `TpValorToStr`. O **valor a cobrar** (`VALORCOBRAR`) não é gravado nem
  devolvido pela API: como no legado (`cdsCliPrecoCalcFields` →
  `CalculaPrecoProduto(TPDIFERENCA, TPVALOR, NUPRECO, NUVALOR)`), ele é calculado
  na tela a partir do preço atual do produto.
- `GET /api/v1/products/{productId}/client-lookups` (leitura) — clientes ativos
  para a combo de inclusão, exatamente `TServicoCliente.DefinirComboCliente`:
  `SELECT IDCLIENTE, NMCLIENTE FROM cliente WHERE STCLIENTE = 1 ORDER BY
  NMCLIENTE`; retorna `[{ id, name }]`.
- `POST /api/v1/products/{productId}/client-prices` — exige `TAG:2059`; corpo
  `{ "clientId": "...", "differenceType": 1|2, "valueType": 1|2, "value": 10 }`.
  Validações: `clientId`/`differenceType`/`valueType`/`value` obrigatórios e nos
  domínios (`clientId` inteiro positivo; `differenceType` 1 ou 2; `valueType` 1
  ou 2; `value >= 0`); cliente precisa existir e estar ativo (`STCLIENTE = 1`,
  senão `400` em `clientId`); regras de desconto de
  `untPrecoDiferenciado.btnAdcPrecoDifClienteClick` — desconto **percentual**
  `< 100` e desconto em **valor** menor que `NUPRECO` do produto (`400` em
  `value`). Grava `IDCLI_PRECO = UUID_SHORT()`, `IDPRODUTO`, `IDCLIENTE`,
  `TPDIFERENCA`, `TPVALOR`, `NUVALOR`, `NMUSUARIO` (usuário do JWT, truncado em
  50) e `DTHRCAD = NOW()`; responde `201` com `{ "id": "..." }`.
- `DELETE /api/v1/products/{productId}/client-prices/{clientPriceId}` — exige
  `TAG:2059`; `DELETE FROM cli_preco WHERE IDCLI_PRECO = @clientPriceId AND
  IDPRODUTO = @productId`; `204`, `404 CLIENT_PRICE_NOT_FOUND` e
  `404 PRODUCT_NOT_FOUND`.
- Diferença (preços diferenciados): no legado o preço era incluído/excluído na
  tela `untPrecoDiferenciado` (exclusão pela tecla Delete, sem confirmação, e
  gravação em lote no "Salvar"); aqui as escritas são imediatas, usam a tag de
  alteração de produto (`TAG:2059`, a mesma das barras/fotos) e o frontend pede
  confirmação antes de excluir.
- As rotas de consulta respondem `404 PRODUCT_NOT_FOUND` para produto
  inexistente ou de outra empresa e lista vazia quando não há registros. Não
  foram incluídas a aba "Estoque" (saldo por local em `estoque_prod`, que
  pertence à fatia de Estoque) nem os preços diferenciados por turno
  (`turno_preco`).

Validações e erros: grupo/subgrupo/departamento/marca precisam existir na
empresa do JWT (`400` com o campo correspondente); payload inválido retorna
`400` (ValidationProblem); `403 ACTOR_NOT_IDENTIFIED` sem usuário/empresa no
JWT; `404 PRODUCT_NOT_FOUND`; `409 PRODUCT_IN_USE`; `503
PRODUCT_DIRECTORY_UNAVAILABLE` (leitura) e `503 PRODUCT_WRITE_UNAVAILABLE`
(escrita) em falha de banco.

Campos fiscais de `produto` de ICMS/ICMS ST/IPI/PIS/COFINS (CST/CSOSN e
alíquotas/reduções/MVA), `NUCFOP` (CFOP da venda) e `STORIGEMPROD` (origem)
passaram a ser lidos e gravados conforme descrito acima. Continuam fora da
escrita, numa futura fatia fiscal/NFC-e, IBS/CBS e regras de tributação que ainda
precisam ser homologadas.

## Clientes (Manager, cadastros)

Implementado sem homologação com o legado. Referências:
`untServicoCliente.pas`, `untCadCliente.pas`, `untLstClientes.pas`,
`untContatos.pas`, `untEnderecoUnico.pas` e tags `2020` (incluir), `2021`
(excluir), `2022` (visualizar), `2023` (alterar) do módulo `2400` do
`untmodprinc.pas`.

O schema ativo **não possui `IDEMPRESA` em `cliente`**: o cadastro é global,
como no legado (não há filtro por empresa nas consultas). O JWT continua
obrigatório e o ator precisa de `sub`/`company_id`.

Leitura (exige `TAG:1011`):

- `GET /api/v1/clients` — paginação (`page`, `pageSize` até 100), filtros
  `search` (nome, `CDCLIENTE`, endereço principal: `ENDER`, `BAIRRO`, `CIDADE`
  — mesmos campos de `ConfigPesq` do legado), `status` (`0` inativo, `1` ativo)
  e `type` (`F`/`J`). Ordenação por `NMCLIENTE` e depois `IDCLIENTE`. Itens com
  id textual, código, nome, tipo, status, documento (CPF ou CNPJ), cidade, UF,
  publicidade por e-mail/SMS e data de cadastro.
- `GET /api/v1/clients/{clientId}` — detalhe com dados PF (`NUCPF`, `NURG`,
  `DTNASC`), PJ (`NMRZSOCIAL`, `NUCNPJ`, `DSINSCREST`), os quatro endereços
  (`IDENDERECO`, `IDENDERECOCOB`, `IDENDERECOFAT`, `IDENDERECOENTREGA`) e os
  contatos (`contato` + `cli_contato`). `400` para id inválido, `404
  CLIENT_NOT_FOUND` para inexistente.

Escrita (tag exata por operação):

- `POST /api/v1/clients` (`TAG:2020`) — `201 { "id": "..." }`. Padrões de
  `AfterInsert`: `STCLIENTE = 1`, `STPUBEMAIL = 0`, `STPUBSMS = 0`,
  `TPCLIENTE = 'F'`, `CDCLIENTE = MAX(CAST(CDCLIENTE AS UNSIGNED))+1` em 6
  dígitos, `DTCAD = NOW()`, `IDCLIENTE = UUID_SHORT()`. Campos: `name` (até 70),
  `type` (`F`/`J`; padrão `F`), `status` (`0`/`1`; padrão `1`), `publicEmail`/
  `publicSms` (`0`/`1`; padrão `0`), PF: `cpf` (15), `rg` (20), `birthDate`
  (`yyyy-MM-dd`); PJ: `corporateName` (70), `cnpj` (20), `stateRegistration`
  (20); `address`, `billingAddress`, `invoiceAddress`, `deliveryAddress` e
  `contacts`.
- `PUT /api/v1/clients/{clientId}` (`TAG:2023`) — `200 { "id": "..." }`. Campos
  omitidos mantêm o valor atual (inclusive `status`, `publicEmail`, `publicSms`);
  o tipo de pessoa **não pode ser alterado** (`dbTpPessoa.ReadOnly := true` no
  legado) — enviar `type` diferente retorna `400` no campo `type`.
- `DELETE /api/v1/clients/{clientId}` (`TAG:2021`) — `204`. O legado tinha
  `ExecutaExclusao` comentado (botão Excluir inócuo); a API executa a exclusão
  em transação, removendo `cli_contato`, contatos órfãos, `clientepf`/
  `clientepj` e `cliente`, e responde `409 CLIENT_IN_USE` quando há vínculo em
  `venda`, `tmp_venda`, `pedido`, `pedido_sitemercado`, `devolucao`,
  `contas_receber`, `vale` ou `cli_preco`.

Endereços e contatos (semântica):

- `address`/`billingAddress`/`invoiceAddress`/`deliveryAddress`: `null` ou
  omitido mantém o endereço atual (no cadastro, fica nulo); objeto com `street`
  preenchido atualiza o `endereco` existente (mesmo `IDENDERECO`) ou insere um
  novo com `UUID_SHORT()`. `street` vazio → `400` no campo `address.street`.
  O `IBGE` é aceito na requisição; a API não consulta a tabela `ceps` como o
  legado.
- `contacts`: `null` mantém os contatos atuais; array (inclusive vazio)
  substitui o conjunto em transação. `type` 1–9 (`untContatos.pas`: 1
  residencial, 2 comercial, 3 recado, 4 Nextel, 5 WhatsApp, 6 e-mail, 7 site,
  8 Facebook, 9 celular); `description1` obrigatório (100); `description2`
  opcional (100); para `type = 6` aplica a validação de e-mail do legado
  (`ValidaEMail` — `@` único, sem espaços/pontos consecutivos/caracteres
  especiais, `@` não adjacente a `com`/`-`/`_`). As tags `2030`/`2031`/`2032`
  usadas pelo grid de contatos no DFM do legado colidem com a área de
  Funcionários; por isso os contatos são gravados sob a tag do cliente.
- Diferenças propositais: troca do conjunto de contatos em bloco (o legado
  inseria/excluía linha a linha), bloqueio de campos PF em cliente PJ (e
  vice-versa) e `400` em referência inválida. Os endereços não são apagados na
  exclusão do cliente (o legado também não os apagava).

Erros: `403 ACTOR_NOT_IDENTIFIED`, `404 CLIENT_NOT_FOUND`, `409 CLIENT_IN_USE`,
`409 CLIENT_WRITE_CONFLICT` (1062), `400 CLIENT_REFERENCE_MISSING` (1452), `503
CLIENT_DIRECTORY_UNAVAILABLE` (leitura) e `503 CLIENT_WRITE_UNAVAILABLE`
(escrita).

## Fornecedores (Manager, cadastros)

Implementado sem homologação com o legado. Referências:
`untServicoFornecedor.pas`, `untCadFornecedor.pas`, `untLstFornecedor.pas`,
`untContatos.pas`, `untEnderecoUnico.pas` e tags do módulo `2500` do
`untmodprinc.pas`: `TAG:2025` (módulo), `TAG:2026` (incluir), `TAG:2027`
(excluir), `TAG:2028` (visualizar), `TAG:2029` (alterar), `TAG:2030`
(exportar).

`fornecedor` também é global (sem `IDEMPRESA`). `IDENDERECO` é `NOT NULL` no
schema e o endereço é obrigatório no cadastro legado (`VerificaObrigatorio`).

Leitura (exige `TAG:1011`):

- `GET /api/v1/suppliers` — paginação, filtros `search` (`NMRZSOCIAL`,
  `NMFANTASIA`, `CDFORN`, `ENDER`, `BAIRRO`, `CIDADE` — mesmos campos de
  `ConfigPesq`), `status` (`0`/`1`) e `type` (`F`/`J`). Ordenação por `CDFORN`
  (legado). Itens com id textual, código, razão social, fantasia, tipo,
  documento, cidade, UF, status e tipo fiscal.
- `GET /api/v1/suppliers/{supplierId}` — detalhe com `DSINSCR`, `TPFISCAL`,
  `STFORNEC`, endereço único e contatos (`contato` + `forn_contato`); `404
  SUPPLIER_NOT_FOUND`.

Escrita:

- `POST /api/v1/suppliers` (`TAG:2026`) — `201 { "id": "..." }`. Padrões de
  `AfterInsert`: `STFORNEC = 1`, `TPFISCAL = 1` (Distribuição), `TPPESSOA = 'J'`,
  `CDFORN = MAX(CAST(CDFORN AS UNSIGNED))+1` em 6 dígitos, `IDFORN =
  UUID_SHORT()`. `address.street` é obrigatório (`400` sem endereço). Campos:
  `corporateName` (70, obrigatório), `tradeName` (70), `type` (`F`/`J`; padrão
  `J`), `document` (20), `stateRegistration` (20), `taxType` (`1` Distribuição,
  `2` Indústria, `3` Simples Nacional; padrão `1`), `status` (`0`/`1`; padrão
  `1`), `address` e `contacts`.
- `PUT /api/v1/suppliers/{supplierId}` (`TAG:2029`) — `200 { "id": "..." }`.
  Campos omitidos preservam o valor atual (inclusive `status`, `taxType`,
  `type` e o endereço quando `address` é `null`). O tipo de pessoa **pode** ser
  alterado (o formulário legado não bloqueia `dbTpPessoa`).
- `DELETE /api/v1/suppliers/{supplierId}` (`TAG:2027`) — `204`. Remove
  `forn_contato`, contatos órfãos, `fornecedor` e o `endereco` (quando não
  referenciado por `empresa`, `cliente`, `funcionario` ou `pedido`). Responde
  `409 SUPPLIER_IN_USE` quando há vínculo em `compra`, `contas_pagar`
  (`IDFORNEC`), `forn_prod` ou `pedido_item`. Observação: o `ExecutaExclusao`
  legado filtrava `forn_contato.IDEMPRESA`, coluna que não existe no schema
  ativo — a exclusão legada estava quebrada; a API usa `IDFORN`.

Documento: `FormatDocument` normaliza o `NUCPFCNPJ` como o legado — 14 dígitos
com `TPPESSOA = 'J'` viram `99.999.999/9999-99` (equivalente a `FormataCNPJ`),
11 dígitos com `'F'` viram `999.999.999-99`; outros valores são gravados como
enviados (trim). Contatos seguem as mesmas regras de Clientes (`forn_contato`).

Erros: `403 ACTOR_NOT_IDENTIFIED`, `404 SUPPLIER_NOT_FOUND`, `409
SUPPLIER_IN_USE`, `409 SUPPLIER_WRITE_CONFLICT`, `400 SUPPLIER_REFERENCE_MISSING`,
`503 SUPPLIER_DIRECTORY_UNAVAILABLE` (leitura) e `503 SUPPLIER_WRITE_UNAVAILABLE`
(escrita).

## Unidades (Manager, cadastros)

Implementado sem homologação com o legado. Referências: `untlstunidade.pas`,
`untcadunid.pas`, `RetornaQueryUnidade` (`gAgilium.pas`) e tags do módulo `2200`
do `untmodprinc.pas`: `TAG:2007` (incluir), `TAG:2008` (excluir), `TAG:2009`
(visualizar), `TAG:2010` (alterar), `TAG:2017` (exportar).

`unidade` é global (sem `IDEMPRESA`): a sigla é gravada em maiúsculas e é a
mesma referência usada por `produto.UNCOMPRA`/`UNVENDA`, que são as colunas de
unidade do cadastro de produtos.

Leitura (exige `TAG:1011`):

- `GET /api/v1/units` — paginação, filtros `search` (`NMSIGLA` e `DSSIGLA`,
  mesma pesquisa da lista legada) e `status` (`0`/`1`). Ordenação por `NMSIGLA`
  (legado). Itens com id textual, sigla, descrição e situação.
- `GET /api/v1/units/{unitId}` — detalhe; `404 UNIT_NOT_FOUND`.

Escrita:

- `POST /api/v1/units` (`TAG:2007`) — `201 { "id": "..." }`. `sigla`
  (obrigatória, até 5, gravada em maiúsculas — o `CharCase=ecUpperCase` legado),
  `description` (obrigatória, até 30) e `status` (`0`/`1`; padrão `1`, como o
  `AfterInsert` legado). `IDUNIDADE = UUID_SHORT()` (o legado usava
  `GerarUUID()`).
- `PUT /api/v1/units/{unitId}` (`TAG:2010`) — `200 { "id": "..." }`. `status`
  omitido preserva o valor atual.
- `DELETE /api/v1/units/{unitId}` (`TAG:2008`) — `204`. No legado a exclusão
  era direta (`PodeExcluir` sempre `True`, sem checagem de vínculo); a API
  responde `409 UNIT_IN_USE` quando a sigla está em `produto.UNCOMPRA` ou
  `produto.UNVENDA` — diferença proposital.

Diferenças propositais vs legado: unicidade da sigla validada em maiúsculas
(`UPPER(NMSIGLA)`) → `409 UNIT_SIGLA_IN_USE` (o erro `1062` do MySQL também é
mapeado para esse código); bloqueio de exclusão em uso; limites explícitos de
5 e 30 caracteres.

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `sigla`, `description`, `unitId`), `404 UNIT_NOT_FOUND`,
`409 UNIT_SIGLA_IN_USE`, `409 UNIT_IN_USE`, `503 UNIT_DIRECTORY_UNAVAILABLE`
(leitura) e `503 UNIT_WRITE_UNAVAILABLE` (escrita).

## Estoque (Manager, cadastros e sublistas)

Implementado sem homologação com o legado. Referências: `untLstEstoque.pas`,
`untcadEstoque.pas`, `untServicoEstoque.pas` e tags do módulo `2900` do
`untmodprinc.pas`: `TAG:2051` (incluir), `TAG:2052` (excluir), `TAG:2053`
(visualizar), `TAG:2054` (alterar), `TAG:2055` (exportar).

`estoque` é escopado pela empresa (`IDEMPRESA`, `bigint`): a API usa sempre a
empresa do JWT. O combo `dbEmpresa` legado listava todas as empresas, mas a
lista (`untLstEstoque.ConfigPesq`) já filtrava pela empresa corrente.

Leitura (exige `TAG:1011`):

- `GET /api/v1/inventory` — paginação, filtros `search` (`DSESTOQUE`), `status`
  (`0`/`1`) e `type` (`1` Combustível, `2` Almoxarifado — `TpEstoqueToStr`).
  Ordenação por `DSESTOQUE` (legado `order by t.dsestoque`). Itens com id
  textual, descrição, tipo, capacidade (`NUCAPACIDADE`), situação e quantidade
  de produtos (`estoque_prod`) — a contagem é acréscimo da API nova.
- `GET /api/v1/inventory/{stockId}` — detalhe; `404 INVENTORY_NOT_FOUND`.
- `GET /api/v1/inventory/{stockId}/products` — saldos (`estoque_prod` +
  `produto`, ordem `NMPRODUTO`, como `qryEstoque` do legado): código, nome,
  quantidade atual (`NUQTD`), custo médio (`VLCUSTOMEDIO`) e último valor de
  compra (`VLULTIMACOMPRA`); `search` filtra por `NMPRODUTO`/`CDPRODUTO`.
- `GET /api/v1/inventory/{stockId}/movements` — histórico (`estoquehst` +
  `produto`, `ORDER BY DTHRHST DESC`): data/hora, produto, tipo (1 Entrada,
  2 Saída, 3 Transferência — `tpHSTToStr`), quantidade (`QTDHST`), usuário e
  descrição.
- `GET /api/v1/inventory/{stockId}/composition` — composição
  (`prod_composicao` + `produto` do produto e do componente): produto,
  componente, quantidade e preço.

As três sublistas são **paginadas** (`page`, `pageSize` padrão 50 e máximo 100)
e devolvem `{ items, page, pageSize, totalCount }` — diferença proposital em
relação ao legado, que carregava tudo: o estoque real "Principal" tem 9.990
produtos e 573.357 movimentações. `VLCUSTOMEDIO`/`VLULTIMACOMPRA` nulos no banco
são devolvidos como `0` (o legado os tratava como campo vazio).

Escrita:

- `POST /api/v1/inventory` (`TAG:2051`) — `201 { "id": "..." }`. `description`
  (obrigatória, até 50), `type` (`1`/`2`; padrão `1`, como o `AfterInsert`),
  `capacity` (0 a 9.999.999,999; padrão `0`) e `status` (`0`/`1`; padrão `1`).
  `IDESTOQUE = UUID_SHORT()` (o legado usava `GerarUUID()`) e `IDEMPRESA` vem
  do JWT.
- `PUT /api/v1/inventory/{stockId}` (`TAG:2054`) — `200 { "id": "..." }`.
  Campos omitidos preservam o valor atual.
- `DELETE /api/v1/inventory/{stockId}` (`TAG:2052`) — `204`. O legado bloqueava
  apenas quando `estoque_prod` tinha linhas (`PodeExcluir`); a API responde
  `409 INVENTORY_IN_USE` quando há registro em `estoque_prod`, `estoquehst` ou
  `prod_composicao` — diferença proposital.

Diferenças propositais vs legado: escopo de empresa sempre pelo JWT (sem combo
de empresa na escrita), `UUID_SHORT()`, bloqueio de exclusão mais amplo que o
`PodeExcluir` legado, contagem de produtos na listagem e limite explícito de
capacidade. `TAG:2053` (visualizar) e `TAG:2055` (exportar) não têm operação
correspondente. A capacidade só é editada para o tipo Combustível, como o
`visibleTpEstoque` legado, mas o valor gravado é preservado quando o tipo é
outro.

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `type`, `description`, `capacity`, `stockId`),
`404 INVENTORY_NOT_FOUND`, `409 INVENTORY_IN_USE`, `409 INVENTORY_WRITE_CONFLICT`,
`400 INVENTORY_REFERENCE_MISSING`, `503 INVENTORY_DIRECTORY_UNAVAILABLE`
(leitura) e `503 INVENTORY_WRITE_UNAVAILABLE` (escrita).

## Relatórios de vendas (Manager, lista detalhada e simplificada)

Implementado sem homologação com o legado. Referências: `untRelVendas.pas/.dfm`,
`untFiltroBase.pas/.dfm` e tags do módulo `5300` do `untmodprinc.pas`:
`TAG:2187` (área Relatórios), `TAG:2188` (Lista de Vendas Detalhada) e
`TAG:2189` (Lista de Vendas Simplificada).

Leitura (escopo sempre pela empresa do JWT, `caixa.IDEMPRESA`), com as mesmas
junções do `qryRel` legado (`venda`, `caixa`, `LEFT JOIN cliente`,
`INNER JOIN funcionario`, `INNER JOIN turno`, `INNER JOIN pdv`,
`LEFT JOIN venda_cancel`):

- `GET /api/v1/reports/sales/simplified` (`TAG:2189`) — `200` com o relatório
  simplificado.
- `GET /api/v1/reports/sales/detailed` (`TAG:2188`) — `200` com o relatório
  detalhado (itens ativos e pagamentos por venda).
- `GET /api/v1/reports/sales/lookups` (`TAG:1011` interina) — funcionários
  ativos da empresa (`funcionario`, `STFUNC = 1`, ordem `NMFUNC`), como o
  `qryFunc` legado.

Parâmetros das consultas: `dateFrom` e `dateTo` (`yyyy-MM-dd`, obrigatórios,
período inclusivo sobre `v.DTHRVENDA`), `employeeId` (opcional, `c.IDFUNC`),
`turnNumber` (opcional, `t.NUTURNO`; `0` equivale a todos, como o filtro
legado), `status` (opcional, lista separada por vírgula com `0` Cancelada e
`1` Ativa, como o checklist `chkStVenda`), `page` (padrão `1`) e `pageSize`
(padrão `50`, máximo `100`).

Resposta: `dateFrom`, `dateTo`, `companyName`
(`NMFANTASIA`/`NMRZSOCIAL`/`CDEMPRESA`), `summary` (`count`, `amount`,
`increase`, `discount`, `total`, `returned`, `netTotal` = `total - returned` —
os totais do `ppSummaryBand2` calculados sobre **todo o período filtrado**),
`currencies` (Detalhamento das Vendas por Moeda: `currencyName`, `total` =
`SUM(vm.VLPAGO - vm.VLTROCO)` por `m.DSMOEDA`), `items` (vendas da página
ordenadas por `DTHRVENDA DESC` com desempate `c.SQCAIXA DESC, v.SQVENDA DESC`),
`page`, `pageSize` e `totalCount`. Cada venda traz `saleId`, `number`
(`SQVENDA`), `soldAt`, `status`, `amount` (`VLVENDA`), `increase` (`VLACRES`),
`discount` (`VLDESC`), `total` (`VLTOTAL`), `returned` (`VLDEV` =
`SUM(venda_item.VLTOTAL)` com `STITEM = 2`), `netTotal` (`VLTOTAL - VLDEV`,
como o campo calculado `VLTOTALG`), `registerNumber` (`SQCAIXA`),
`operatorName` (`NMFUNC`), `pointOfSaleName` (`DSPDV`), `customerName`,
`customerDocument` (`NUCPFCNPJ`), `turnNumber`, `turnDate`, `cancelledBy`,
`cancelledAt`, `items` e `payments`.

No modo detalhado, `items` recebe os itens ativos da venda
(`venda_item` + `produto`, `STITEM = 1`, ordem `SQITEM`) com `sequence`,
`productName`, `unitPrice` (`VLUNIT`), `quantity` (`NUQTD`), `total`
(`VLTOTAL`) e `status`, e `payments` recebe `venda_moeda` + `moeda` com
`currencyName` (`DSMOEDA`) e `amount` (`VLPAGO - VLTROCO`). No modo
simplificado essas duas listas vêm vazias.

Diferenças propositais vs legado: paginação no lugar do PDF com todas as
linhas (os totais e o detalhamento por moeda continuam sendo do período
inteiro); período validado no servidor (`400` quando `dateFrom > dateTo`, o
legado ajustava a data final para a inicial); a data inicial e a final são
obrigatórias; escopo pela empresa do JWT (`caixa.IDEMPRESA`), que o legado não
aplicava; desempate na ordenação para páginas estáveis; `LEFT JOIN ca_usuarios`
para exibir o usuário que cancelou; impressão em nova janela do
navegador, sem impressora térmica/PDF; `TAG:2187` (área Relatórios) sem
operação correspondente.

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`dateFrom`, `dateTo`,
`employeeId`, `turnNumber`, `status`, `page`, `pageSize`) e
`503 SALES_REPORT_UNAVAILABLE`.

## Posição de Estoque Geral (Manager, relatório)

Implementado sem homologação com o legado. Referências: `untRelEstoque.pas/.dfm`,
`untFiltroBase.pas/.dfm`, `untServicoEstoque.pas` (`tpEstoqueToStr`) e a tag
`TAG:2195` do módulo `5300` do `untmodprinc.pas`.

Leitura (escopo sempre pela empresa do JWT, `estoque.IDEMPRESA`):

- `GET /api/v1/reports/stock-position` (`TAG:2195`) — `200` com o relatório
  paginado. Parâmetros: `stockId` (obrigatório, `400` quando ausente ou
  inválido — "É obrigatório selecionar um estoque."), `groupId` (opcional,
  `p.IDGRUPO`), `onlyBelowMinimum` (`true`/`false`, opcional, aplica
  `ep.NUQTD < COALESCE(p.NUQTDMIN, 0)`, como o `chkEstMin` legado), `page`
  (padrão `1`) e `pageSize` (padrão `50`, máximo `100`). Junções idênticas às
  do `qryRel` legado: `estoque` → `INNER JOIN estoque_prod` → `INNER JOIN
  produto` → `INNER JOIN prod_grupo` (produto sem grupo não aparece, como no
  legado). `404 STOCK_POSITION_STOCK_NOT_FOUND` quando o estoque não é da
  empresa.
- `GET /api/v1/reports/stock-position/lookups` (`TAG:1011` interina) — estoques
  (`estoque`, `STESTOQUE = 1`, ordem `DSESTOQUE`, como `qryEstoque`) e grupos de
  produto (`prod_grupo`, `STATIVO = 1`, ordem `NMGRUPO`, como `qryProdGrupo`).

Resposta: `stockId`, `stockDescription` (`DSESTOQUE`), `stockType` (`TPESTOQUE`:
`1` Combustível, `2` Almoxarifado), `companyName`
(`NMFANTASIA`/`NMRZSOCIAL`/`CDEMPRESA`), `summary` (`productCount` =
`COUNT(*)` como o `ppDBCalc5`, `totalQuantity` = `SUM(ep.NUQTD)` e
`totalFinancialValue` = `SUM(ep.NUQTD * p.VLCUSTOMEDIO)` sobre todo o filtro),
`items`, `page`, `pageSize` e `totalCount`. Cada item traz `productId`,
`productCode` (`CDPRODUTO`), `productName` (`NMPRODUTO`), `groupName`
(`NMGRUPO`), `quantity` (`ep.NUQTD`), `averageCost` (`VLCUSTOMEDIO`),
`financialValue` (`ep.NUQTD * VLCUSTOMEDIO`), `minimumQuantity` (`NUQTDMIN`),
`belowMinimum` e `situation` (`Abaixo do mínimo` / `Normal`, calculada como o
campo `situacao` do `cdsRelCalcFields` legado). Ordem: `NMPRODUTO`,
`IDPRODUTO`.

Diferenças propositais vs legado: paginação no lugar do PDF completo (os totais
continuam sendo do filtro inteiro); ordenação por `NMPRODUTO` (o legado não
ordenava); `totais de quantidade e valor financeiro` adicionais ao
`productCount` do legado; estoque obrigatório validado no servidor (`400`); o
estoque precisa pertencer à empresa do JWT; impressão em nova janela do
navegador, sem impressora térmica/PDF; `TAG:2187` (área Relatórios) sem
operação correspondente.

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`stockId`, `groupId`,
`onlyBelowMinimum`, `page`, `pageSize`), `404 STOCK_POSITION_STOCK_NOT_FOUND` e
`503 STOCK_POSITION_UNAVAILABLE`.

## Diferença de Caixa (Manager, relatório)

Implementado sem homologação com o legado. Referências:
`untRelDiferencaCaixa.pas/.dfm` e a tag `TAG:2190` (Diferença de Caixa) do
módulo `5300` do `untmodprinc.pas`.

Leitura (escopo sempre pela empresa do JWT, `caixa.IDEMPRESA`):

- `GET /api/v1/reports/cash-difference` (`TAG:2190`) — `200` com o relatório
  paginado. Parâmetros: `dateFrom` e `dateTo` (obrigatórios, `yyyy-MM-dd`;
  `400` quando ausentes, inválidos ou com início posterior ao fim) — filtram
  `c.DTHRFECH >= dateFrom` e `c.DTHRFECH < dateTo + 1 dia` (intervalo inclusivo
  de datas de fechamento, como `DATE(c.DTHRFECH) BETWEEN` do legado),
  `employeeId` (opcional, `c.IDFUNC`), `page` (padrão `1`) e `pageSize`
  (padrão `50`, máximo `100`). Junções idênticas às do legado: `caixa AS c`
  `INNER JOIN funcionario AS f ON f.IDFUNC = c.IDFUNC`, sempre com
  `c.VLFECH <> 0`, `c.DTHRFECH IS NOT NULL` e `c.IDEMPRESA = empresa do JWT`.
- `GET /api/v1/reports/cash-difference/lookups` (`TAG:1011` interina) —
  funcionários ativos (`funcionario`, `STFUNC = 1`, ordem `NMFUNC`).

Resposta: `dateFrom`, `dateTo`, `companyName`
(`NMFANTASIA`/`NMRZSOCIAL`/`CDEMPRESA`), `summary` (sobre todo o período
filtrado: `registerCount` = caixas com diferença, `missingCount`/`totalMissing`
= `VLFECH > 0`, `surplusCount`/`totalSurplus` = `VLFECH < 0` em valor absoluto,
totais arredondados em 2 casas), `items`, `page`, `pageSize` e `totalCount`.
Cada item traz `cashRegisterId` (`c.IDCAIXA`), `registerNumber` (`c.SQCAIXA`),
`operatorId` (`c.IDFUNC`), `operatorName` (`f.NMFUNC`), `openingAmount`
(`c.VLABT`), `closingAmount` (`c.VLFECH`), `amount` (valor exibido, absoluto),
`type` (`1` Faltando quando `VLFECH > 0`; `2` Sobrando quando `VLFECH < 0`),
`classification` (`Faltando`/`Sobrando`) e `openedAt`/`closedAt`
(`c.DTHRABT`/`c.DTHRFECH`). Ordem: `c.DTHRFECH DESC`, `c.IDCAIXA DESC` (o
legado ordenava só por `DTHRFECH DESC`).

Diferenças propositais vs legado: paginação no lugar do PDF completo (o
`summary` continua sendo do filtro inteiro); desempate por `IDCAIXA DESC` na
ordem; `summary` com contagens e totais de Faltando/Sobrando (o legado só lista
as linhas); datas e valores validados no servidor; a empresa vem sempre do JWT;
impressão em nova janela do navegador, sem impressora térmica/PDF; `TAG:2187`
(área Relatórios) sem operação correspondente.

Hipótese pendente: no DFM extraído as duas colunas de data/hora
(`Data/hora Abert.` e `Data/hora Fech.`) apontam para `DTHRFECH`; a
implementação usa `DTHRABT` na abertura e `DTHRFECH` no fechamento. Confirmar
com o legado em execução.

Erros: `403` sem `TAG:2190` (ou `403 ACTOR_NOT_IDENTIFIED` sem
`sub`/`company_id`), `400` de validação (`dateFrom`, `dateTo`, `employeeId`,
`page`, `pageSize`) e `503 CASH_DIFFERENCE_UNAVAILABLE`.

## Vales (Manager, controle e cupom)

Implementado sem homologação com o legado. Referências: `untLstVale.pas`,
`untCadVale.pas`, `untServicoVale.pas`, `untRelCupomVale.pas` e tags do
módulo `5400` do `untmodprinc.pas`: `TAG:2198` (área Controle de Vales),
`TAG:2199` (incluir), `TAG:2200` (cancelar), `TAG:2201` (visualizar),
`TAG:2202` (alterar), `TAG:2203` (exportar) e `TAG:2204` (imprimir cupom do
vale).

`vale` é escopada pela empresa (`IDEMPRESA`): todas as consultas e escritas
usam a empresa do JWT. `TPVALE`: `1` Vale Troca, `2` Vale Presente, `3` Vale
Promocional (`tpValeToStr`). `STVALE`: `0` Cancelado, `1` Ativo, `2` Utilizado
(`stValeToStr`).

Leitura (exige `TAG:1011` interina):

- `GET /api/v1/vouchers` — paginação, filtros `search` (`CDVALE`, `CDBARRA`,
  `NMCLIENTE` — os campos do `ConfigPesq` legado), `status` (`0`/`1`/`2`),
  `dateFrom` e `dateTo` (`yyyy-MM-dd`, período inclusivo sobre `DTHRVALE`).
  `LEFT JOIN cliente` e ordem `DTHRVALE DESC` (como a listagem legada). Itens
  com código do vale, data e hora, cliente, tipo, valor, situação e código de
  barras.
- `GET /api/v1/vouchers/{voucherId}` — detalhe do vale.
- `GET /api/v1/vouchers/client-options?search=` — até 200 clientes ativos
  (`STCLIENTE = 1`, ordem `NMCLIENTE`), como o `qryCli` legado.
- `GET /api/v1/vouchers/{voucherId}/coupon` (`TAG:2204`) — dados do cupom para
  impressão: empresa (`NMRZSOCIAL`/`NMFANTASIA` e `NUCNPJ`), cliente (nome e
  CPF/CNPJ de `clientepf`/`clientepj`), tipo, código, data, valor e código de
  barras. Somente vale Ativo (`409 VOUCHER_NOT_ACTIVE`), como o "Somente vales
  abertos podem ser impressos." do legado.

Escrita:

- `POST /api/v1/vouchers` (`TAG:2199`) — `201 { id, code, barcode }`. Campos:
  `code` (opcional, 1 a 6 dígitos; em branco gera
  `MAX(CAST(CDVALE AS UNSIGNED)) + 1` em 6 dígitos como `gerarCDVALE`, pulando
  códigos já usados pela empresa), `clientId` (opcional, cliente ativo),
  `type` (`1`..`3`, padrão `3` Promocional como o `AfterInsert` legado) e
  `value` (>= 0, até 99.999.999,99, arredondado em 2 casas). Reproduz o
  `AfterInsert`/`BeforePost` do cadastro: `IDVALE = UUID_SHORT()`,
  `DTHRVALE = NOW()`, `STVALE = 1`, `CDBARRA` = `yyMMdd` + 4 dígitos únicos
  (`GerarCodigoDeBarras`, até 100 tentativas; `409 VOUCHER_WRITE_CONFLICT` se
  esgotar).
- `PUT /api/v1/vouchers/{voucherId}` (`TAG:2202`) — `200 { id, code, barcode }`.
  Somente vale Ativo (`409 VOUCHER_NOT_ACTIVE`); Vale Troca bloqueado
  (`409 VOUCHER_EXCHANGE_LOCKED`, "Vale troca só pode ser modificado através
  do módulo de devoluções."); altera `CDVALE`, `IDCLIENTE` e `VLVALE`; o tipo
  não é editável (`409 VOUCHER_TYPE_NOT_EDITABLE`) e código já usado na
  empresa retorna `409 VOUCHER_CODE_IN_USE`.
- `POST /api/v1/vouchers/{voucherId}/cancel` (`TAG:2200`) — `200 { id, code,
  barcode }`. Grava `STVALE = 0`; vale Utilizado retorna
  `409 VOUCHER_ALREADY_USED`; em Vale Troca limpa `devolucao.IDVALE`
  (`CancelarVale` legado). Idempotente para vale já cancelado.

Diferenças propositais vs legado: escopo de empresa sempre pelo JWT;
`UUID_SHORT()` em vez de `GerarUUID()`; código do vale validado (somente
dígitos, até 6) e único por empresa (o legado não verificava duplicidade);
tipo selecionável na inclusão (o legado abria o combo travado em Promocional);
cancelamento de Vale Troca não exige que exista devolução vinculada (o legado
retornava falso quando o `UPDATE` em `devolucao` não afetava linha); impressão
do cupom em nova janela do navegador, sem impressora térmica/PDV da máquina;
`TAG:2201` (Visualizar) e `TAG:2203` (Exportar) sem operação correspondente;
o cupom omite endereço, telefones e e-mail da empresa (presentes no relatório
legado).

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `dateFrom`, `dateTo`, `clientId`, `code`, `type`, `value`,
`voucherId`), `404 VOUCHER_NOT_FOUND`, `400 VOUCHER_CLIENT_NOT_FOUND`,
`409 VOUCHER_NOT_ACTIVE`, `409 VOUCHER_EXCHANGE_LOCKED`,
`409 VOUCHER_ALREADY_USED`, `409 VOUCHER_CODE_IN_USE`,
`409 VOUCHER_TYPE_NOT_EDITABLE`, `409 VOUCHER_WRITE_CONFLICT`,
`400 VOUCHER_REFERENCE_MISSING`, `503 VOUCHER_DIRECTORY_UNAVAILABLE` e
`503 VOUCHER_WRITE_UNAVAILABLE`.

## Perdas e sobras (Manager, cadastros e recursos)

Implementado sem homologação com o legado. Referências: `untLstPerdas.pas`,
`untCadPerda.pas`, `untServicoPerda.pas`, `untServicoEstoque.pas` e tags do
módulo `3900` do `untmodprinc.pas`: `TAG:2102` (incluir), `TAG:2103`
(excluir), `TAG:2104` (visualizar), `TAG:2105` (alterar) e `TAG:2106`
(exportar); a área `Perdas` é `TAG:2101`.

`perda` é escopada pela empresa (`IDEMPRESA`): todas as consultas e escritas
usam a empresa do JWT. `TPMOV`: `1` Perda (baixa), `2` Sobra (entrada).
`TPPERDA`: `1` Quebra ou Inutilização, `2` Devolução de Cliente, `3` Validade
Vencida, `4` Acerto de Saldo, `5` Falha Operacional, `6` Outros
(`tpMovToStr`/`tpPerdaToStr` legados).

Leitura (exige `TAG:1011` interina):

- `GET /api/v1/losses` — paginação, filtros `search` (`CDPERDA`, `NMPRODUTO`,
  `DSESTOQUE`, `U.NOME` — os campos textuais do `ConfigPesq` legado),
  `movement` (`1`/`2`), `reason` (`1`..`6`), `dateFrom` e `dateTo`
  (`yyyy-MM-dd`, período inclusivo sobre `DTHRPERDA`). Ordenação por
  `DTHRPERDA DESC` e `INNER JOIN` em `estoque`, `produto` e `ca_usuarios`
  (como a listagem legada). Itens com código, data, produto, estoque,
  quantidade, unidade (`UNVENDA`), movimento, motivo, usuário e observações.
- `GET /api/v1/losses/{lossId}` — detalhe com `averageCost` (`VLCUSTOMEDIO`) e
  `historyId` (`IDESTOQUEHST`); usa `LEFT JOIN` para não esconder registros
  com referência ausente.
- `GET /api/v1/losses/lookups` — estoques da empresa (`estoque`, ordem
  `DSESTOQUE`, sem filtro de situação, como `qrEstoque` legado).
- `GET /api/v1/losses/product-options?search=` — até 200 produtos da empresa
  (`NMPRODUTO`/`CDPRODUTO`), ordenados por `NMPRODUTO`, excluindo `CTPRODUTO`
  `2` (composto) e `3` (combo); o legado listava todos no combo e recusava no
  lançamento.

Escrita:

- `POST /api/v1/losses` (`TAG:2102`) — `201 { id, code }`. Campos: `stockId`
  (estoque da empresa), `productId` (produto da empresa), `movement` (`1`/`2`),
  `reason` (`1`..`6`), `quantity` (> 0, até 9.999.999,999, arredondada em 3
  casas como `FormatFloat('#0.000')`) e `observation` (até 200). Reproduz
  `InserirPerda`/`LancarPerda` e o `BeforePost`/`OnAposGravar` do cadastro em
  transação: `CDPERDA` = `MAX(CAST(CDPERDA AS UNSIGNED)) + 1` em 6 dígitos
  (`gerarCDPERDA`), `IDPERDA = UUID_SHORT()`, `DTHRPERDA = NOW()`,
  `IDUSUARIO` = claim `sub`, `VLCUSTOMEDIO` = custo médio atual do produto;
  Perda faz baixa (`estoque_prod`: subtrai ou insere saldo negativo, como
  `RealizarRetiradaEstoque`) e Sobra faz entrada (`RealizarEntradaEstoque`);
  grava `estoquehst` com `TPHST` `2` (saída) ou `1` (entrada), `IDITEM` e
  `IDLANC` nulos, `NMUSUARIO` do claim `unique_name` (até 50) e `DSHST`
  "Baixa|Entrada pelo lançamento de Perda|Sobra nº {CDPERDA} | motivo:
  {motivo} | Obs: {observação}" (até 250), e grava `perda.IDESTOQUEHST`.
  Produto COMBO/COMPOSTO retorna `409 LOSS_BLOCKED_PRODUCT`.
- `PUT /api/v1/losses/{lossId}` (`TAG:2105`) — `200 { id, code }`. Edição
  restrita a `reason` e `observation`; recomputa a descrição do `estoquehst`
  vinculado. Alterar `stockId`, `productId`, `movement` ou `quantity` retorna
  `409 LOSS_NOT_EDITABLE`.
- `DELETE /api/v1/losses/{lossId}` (`TAG:2103`) — `204`. Remove somente a linha
  de `perda` (paridade com `ExecutaExclusao`), sem estornar estoque ou histórico.

Diferenças propositais vs legado: escopo de empresa sempre pelo JWT;
`UUID_SHORT()` em vez de `GerarUUID()`; validação de estoque e produto da
empresa no servidor; numeração `CDPERDA` com conflito quando passa de 999999;
edição não relança a movimentação de estoque (o `OnAposGravar` legado chamava
`LancarPerda` também na alteração, duplicando baixa/entrada); exclusão não
estorna estoque (o legado também não); `TAG:2104` (visualizar) e `TAG:2106`
(exportar) sem operação correspondente.

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `movement`, `reason`, `dateFrom`, `dateTo`, `stockId`, `productId`,
`quantity`, `observation`, `lossId`), `404 LOSS_NOT_FOUND`, `400
LOSS_STOCK_NOT_FOUND`, `400 LOSS_PRODUCT_NOT_FOUND`, `409
LOSS_BLOCKED_PRODUCT`, `409 LOSS_NOT_EDITABLE`, `409 LOSS_WRITE_CONFLICT`,
`400 LOSS_REFERENCE_MISSING`, `503 LOSS_DIRECTORY_UNAVAILABLE` e `503
LOSS_WRITE_UNAVAILABLE`.

## Devoluções (Manager, cadastros, recursos e sublistas)

Implementado sem homologação com o legado. Referências: `untLstDevolucao.pas`,
`untCadDevolucao.pas`, `untServicoDevolucao.pas`, `untServicoVale.pas` e tags do
módulo `5000` do `untmodprinc.pas`: `TAG:2168` (incluir), `TAG:2169`
(cancelar), `TAG:2170` (visualizar), `TAG:2171` (alterar), `TAG:2172`
(exportar), `TAG:2173` (realizar devolução) e `TAG:2174` (gerar vale troca).

`devolucao` é escopada pela empresa (`IDEMPRESA`): todas as consultas e escritas
usam a empresa do JWT. Status (`STDEV`): `0` Cancelada, `1` Aberta, `2`
Realizada (`stDevToStr`).

Leitura (exige `TAG:1011`):

- `GET /api/v1/returns` — paginação, filtros `search` (`CDDEV`, `NMCLIENTE`,
  `DSMOTDEV` — os campos textuais de `ConfigPesq`) e `status` (`0`/`1`/`2`).
  Ordenação por `DTHRDEV DESC` (legado). Itens com venda (`SQVENDA`), caixa
  (`SQCAIXA`), data da venda, cliente, motivo e vale troca (`IDVALE`/`CDVALE`).
- `GET /api/v1/returns/{returnId}` — detalhe com `items` (itens devolvidos) e
  `saleItems` (todos os itens da venda vinculada, com `status`, quantidade/valor
  devolvidos e `selected`, usados pela edição).
- `GET /api/v1/returns/lookups?date=yyyy-MM-dd` — motivos ativos
  (`motivo_devolucao`, `STMOTDEV = 1`, ordem `DSMOTDEV`) e vendas ativas da
  empresa na data (`venda` + `caixa`, `STVENDA = 1`, ordem `SQCAIXA DESC,
  SQVENDA DESC`, limitadas a 200).
- `GET /api/v1/returns/sales/{saleId}/items` — venda + itens ativos
  (`venda_item.STITEM = 1`) para montar a devolução.
- `GET /api/v1/returns/{returnId}/items` — itens da devolução (`devolucao_item` +
  `venda_item` + `produto`, ordem `NMPRODUTO`, como o `qryItem` legado).
- `GET /api/v1/returns/{returnId}/sale-items` — itens da venda com o que foi
  devolvido nesta devolução.
- `GET /api/v1/returns/{returnId}/voucher` — `{ generated, voucher }` com o vale
  troca gerado (`vale`) ou `generated: false`.

Escrita:

- `POST /api/v1/returns` (`TAG:2168`) — `201 { "id": "..." }`. Campos: `saleId`
  (venda ativa da empresa), `reasonId` (motivo ativo da empresa), `observation`
  (até 200) e `items[{ saleItemId, quantity, value }]` — cada item deve pertencer
  à venda, estar ativo (`STITEM = 1`), com `quantity` > 0 e no máximo a vendida e
  `value` >= 0. `CDDEV` = `MAX(CAST(CDDEV AS UNSIGNED)) + 1` em 6 dígitos
  (`gerarCDDEV`), `STDEV = 1`, `DTHRDEV = NOW()`, `IDCLIENTE` = cliente da venda,
  `IDDEV = UUID_SHORT()` e `VLTOTALDEV` = soma dos valores dos itens (calculada
  no servidor).
- `PUT /api/v1/returns/{returnId}` (`TAG:2171`) — `200 { "id": "..." }`. Somente
  com `STDEV = 1` (`409 RETURN_NOT_OPEN`); substitui os itens em transação (como
  o `OnAposGravar` legado).
- `POST /api/v1/returns/{returnId}/cancel` (`TAG:2169`) — `200 { "id": "..." }`.
  Somente `STDEV = 1` (`409 RETURN_NOT_OPEN`); grava `STDEV = 0` (o legado não
  exclui a linha).
- `POST /api/v1/returns/{returnId}/realize` (`TAG:2173`) — `200 { "id": "..." }`.
  Somente `STDEV = 1`. Em transação, reproduz `RealizarDevolucao`: para cada item
  faz a entrada de estoque no estoque do PDV do caixa
  (`caixa.IDPDV → pdv.IDESTOQUE`) — insere ou soma em `estoque_prod` e grava
  `estoquehst` com `TPHST = 1` e `DSHST` "Entrada pela devolução nº {CDDEV},
  referente a venda nº {SQVENDA} do caixa nº {SQCAIXA}" —, marca
  `venda_item.STITEM = 2` e grava `STDEV = 2`. Erros: `409 RETURN_WITHOUT_STOCK`
  (PDV sem estoque) e `409 RETURN_ITEM_NOT_ACTIVE` (item já devolvido).
- `POST /api/v1/returns/{returnId}/voucher` (`TAG:2174`) — `201 { id, code,
  barcode, value }`. Somente `STDEV = 2` (`409 RETURN_NOT_REALIZED`) e sem vale
  anterior (`409 RETURN_VOUCHER_EXISTS`). Reproduz `GerarValeTroca`/`GerarVale`:
  `CDVALE` sequencial de 6 dígitos (`MAX(CAST(CDVALE AS UNSIGNED)) + 1`),
  `CDBARRA` = `yyMMdd` + 4 dígitos aleatórios únicos (até 100 tentativas),
  `TPVALE = 1` (Vale Troca), `STVALE = 1` (Ativo), `VLVALE = VLTOTALDEV`,
  `IDVALE = UUID_SHORT()`; grava `devolucao.IDVALE`.

Diferenças propositais vs legado: escopo de empresa sempre pelo JWT; cliente
derivado da venda (o cadastro legado tinha combo de clientes); `UUID_SHORT()` em
vez de `GerarUUID()`; bloqueio no servidor de itens já devolvidos (`STITEM <> 1`)
e de quantidade maior que a vendida; validação de motivo e venda ativos; limite
de 200 vendas na lista de lookups; `TAG:2170` (visualizar) e `TAG:2172`
(exportar) sem operação correspondente.

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `date`, `saleId`, `reasonId`, `observation`, `items`,
`returnId`), `404 RETURN_NOT_FOUND`, `404 RETURN_SALE_NOT_FOUND`,
`409 RETURN_NOT_OPEN`, `409 RETURN_NOT_REALIZED`, `409 RETURN_VOUCHER_EXISTS`,
`409 RETURN_WITHOUT_STOCK`, `409 RETURN_ITEM_NOT_ACTIVE`,
`409 RETURN_WRITE_CONFLICT`, `400 RETURN_REFERENCE_MISSING`,
`503 RETURN_DIRECTORY_UNAVAILABLE` e `503 RETURN_WRITE_UNAVAILABLE`.

## Compras (Manager, cadastros, recursos e sublistas)

Implementado sem homologação com o legado. Referências: `untLstCompras.pas/.dfm`,
`untcadCompra.pas/.dfm`, `Servicos\untServicoCompra.pas`,
`Servicos\untServicoEstoque.pas`, `Servicos\untServicoProduto.pas` e tags da
área `3400` do `untmodprinc.pas`: `TAG:2067` (incluir), `TAG:2068` (cancelar
compra), `TAG:2069` (visualizar), `TAG:2070` (alterar), `TAG:2071` (exportar) e
`TAG:2072` (efetivar compra).

`compra` é escopada pela empresa (`IDEMPRESA`): todas as consultas e escritas
usam a empresa do JWT. Status (`STCOMPRA`, `stCompraToStr`): `1` Aberta, `2`
Efetivada, `3` Cancelada. Tipo de comprovante (`TPCOMPROVANTE`,
`tpComprovanteToStr`): `1` NFe, `2` NFCe, `3` NFSe, `4` Cupom Fiscal, `5`
Recibo, `6` Nota Fiscal Papel, `7` Outros. Manifesto (`compra_fiscal.STMANIFESTO`,
`stManifestoToStr`): `0` Não manifestada, `1` Manifestada com aceite, `2`
Manifestada sem aceite.

Leitura (exige `TAG:1011`):

- `GET /api/v1/purchases` — paginação, filtros `search` (`CDCOMPRA`, `NUNF`,
  `NMFANTASIA` e `DTCOMPRA` em `dd/MM/yyyy` — os campos de `ConfigPesq`) e
  `status` (`1`/`2`/`3`). Ordenação por `CDCOMPRA DESC` (legado). Itens com
  fornecedor (`NMFANTASIA`), turno (`DTTURNO`/`NUTURNO`), nota (`NUNF`,
  `DSSERIENF`), `TPCOMPROVANTE`, `VLTOTPROD`, `VLTOTAL`, `STIMPORTADA`,
  `itemsCount` e `pendingItemsCount` (itens com `IDPRODUTO IS NULL`). Usa
  `LEFT JOIN` em `fornecedor` e `turno` (o legado usava `INNER JOIN`).
- `GET /api/v1/purchases/{purchaseId}` — detalhe do cabeçalho (fornecedor,
  turno, datas, comprovante, chave da NFe, CFOP, valores ICMS/IPI/frete/seguro/
  outras/desconto/isenção/ICMS retido, totais, observação, `STIMPORTADA`) com os
  itens (`items`), `manifestStatus` e `hasXml`.
- `GET /api/v1/purchases/lookups` — fornecedores (ordem `NMFANTASIA`), turnos da
  empresa (últimos 100, `label` `dd/MM/yyyy - Nº n`), estoques ativos da empresa
  (`STESTOQUE = 1`) e unidades ativas (`STATIVO = 1`, `NMSIGLA`/`DSSIGLA`).
- `GET /api/v1/purchases/lookups/products?search=` — busca de produtos ativos da
  empresa para os itens (`STPRODUTO = 1` e `CTPRODUTO IN ('1','4')`, filtro por
  `CDPRODUTO`/`NMPRODUTO`, ordem `NMPRODUTO`, limite de 50), retornando
  `relation` (`NURELACAO`) e `price` (`NUPRECO`).
- `GET /api/v1/purchases/{purchaseId}/items` — itens (`compra_item` +
  `produto` + `estoque`, ordem `NMPRODUTO`, como o `qryItem` legado) com
  descrição NF, unidade, quantidade, relação efetiva (item ou produto),
  `unitPrice`, `costPrice` (= `VLUNIT / NURELACAO`), total, estoque, CFOP, EAN,
  NCM, CEST, validade, `newSalePrice` (`VLNOVOPRECOVENDA`) e situação do
  produto.
- `GET /api/v1/purchases/{purchaseId}/fiscal` — `{ manifestStatus, hasXml,
  invoiceKey, invoiceNumber, invoiceSerie, invoiceDate }` (`compra_fiscal`; o
  XML em `DSXML` não trafega na resposta, apenas o indicador `hasXml`).

Escrita:

- `POST /api/v1/purchases` (`TAG:2067`) — `201 { "id": "..." }`. Campos:
  `supplierId` (obrigatório), `shiftId` (opcional), `documentType` (`1..7`,
  padrão `1`), `purchasedAt` (`yyyy-MM-dd`, padrão hoje), `invoiceDate`,
  `invoiceNumber` (30), `invoiceSerie` (30), `invoiceKey` (50; única entre
  compras não canceladas da empresa — `ExisteCompraPorChaveAcesso`), `cfop`
  (`1..9999`, padrão `1102`), valores `icmsWithheld`, `icms`, `ipi`, `freight`,
  `insurance`, `others`, `discount`, `exemption` (>= 0, padrão `0`),
  `observation` (500) e `items` (1..500) com `productId` (opcional), `description`
  (100, obrigatória), `unit` (5, obrigatória), `quantity` > 0, `relation`
  (opcional; se vazio usa `NURELACAO` do produto), `unitPrice` > 0, `stockId`
  (opcional; se vazio usa o primeiro estoque ativo), `cfop` (padrão do
  cabeçalho), `ean` (50), `ncm` (20), `cest` (20) e `newSalePrice` (>= 0).
  `CDCOMPRA` = `MAX(CAST(CDCOMPRA AS UNSIGNED)) + 1` em 6 dígitos
  (`gerarCDCOMPRA`), `STCOMPRA = 1`, `DTCAD = NOW()`, `STIMPORTADA = 0`,
  `IDCOMPRA`/`IDITEM = UUID_SHORT()`; `VLTOTAL` por item = `NUQTD * VLUNIT`,
  `VLTOTPROD` = soma dos itens e `VLTOTAL` = `VLTOTPROD + VLICMS + VLIPI +
  VLFRETE + VLSEGURO + VLOUTROS − (VLISENCAO + VLDESCONTO + VLICMSRETIDO)`
  (fórmula do `OnAposGravar`), calculados no servidor. Os demais campos fiscais
  do item (`VLIPI`, `VLBSRET`, alíquotas etc.) ficam zerados como no
  `cdsItensAfterInsert`.
- `PUT /api/v1/purchases/{purchaseId}` (`TAG:2070`) — `200 { "id": "..." }`.
  Somente com `STCOMPRA = 1` (`409 PURCHASE_NOT_OPEN`) e não importada
  (`409 PURCHASE_IMPORTED`, como o `BloquearImportada` do legado); substitui o
  cabeçalho e regrava os itens em transação.
- `POST /api/v1/purchases/{purchaseId}/cancel` (`TAG:2068`) — `200 { "id": "..." }`.
  `3` (cancelada) → `409 PURCHASE_NOT_CANCELLABLE` (mensagem legada "Somente
  compras com status ABERTA ou EFETIVADA podem ser canceladas."). Aberta: apenas
  grava `STCOMPRA = 3`. Efetivada: em transação, para cada movimento de entrada
  ligado ao item (`estoquehst` com `IDITEM = compra_item.IDITEM` e `TPHST = 1`)
  faz a retirada no estoque — insere ou subtrai em `estoque_prod` (negativo na
  inserção, como `RealizarRetiradaEstoque`) e grava `estoquehst` com `TPHST = 2`,
  `DSHST` "Retirada do estoque devido ao cancelamento da compra Nº {CDCOMPRA}" e
  `QTDHST` igual ao da entrada —, e grava `STCOMPRA = 3`. Se algum movimento
  possuir `IDLANC` (lançamento contábil) → `409 PURCHASE_HAS_ACCOUNTING_ENTRY`.
- `POST /api/v1/purchases/{purchaseId}/realize` (`TAG:2072`, "Efetivar compra") —
  `200 { "id": "..." }`. Somente `STCOMPRA = 1` (`409 PURCHASE_NOT_OPEN`).
  Valida: itens (`409 PURCHASE_WITHOUT_ITEMS`), estoque em todos os itens
  (`400 items`), produto em todos os itens (`409 PURCHASE_ITEM_WITHOUT_PRODUCT`),
  produto ativo (`409 PURCHASE_PRODUCT_NOT_ACTIVE`) e produto não COMBO/COMPOSTO
  (`CTPRODUTO` '2'/'3' → `400 items`, como `RealizarEntradaEstoque`). Em
  transação, reproduz `EfetivarCompra`: relação = `NURELACAO` do item ou do
  produto (1 quando ambas zeradas), `qtdEntrada = NUQTD * relação`,
  `vlUnitarioVenda = VLUNIT / relação`; atualiza `produto` com custo médio
  ponderado (`VLCUSTOMEDIO` = `((qtdEstoque * custoAtual) + (qtdEntrada *
  vlUnitarioVenda)) / (qtdEntrada + qtdEstoque)` arredondado a 3 casas, com
  `qtdEstoque = SUM(estoque_prod.NUQTD)` limitado a zero — `AtualizarCustoMedio`)
  e `VLULTIMACOMPRA = vlUnitarioVenda`; se `VLNOVOPRECOVENDA > 0` e diferente do
  preço atual (3 casas) grava histórico em `prod_preco` e atualiza `NUPRECO`
  (`AtualizarPrecoVenda`); realiza a entrada de estoque (`estoque_prod` +
  `estoquehst` com `TPHST = 1`, `IDITEM = compra_item.IDITEM`, `DSHST` "Entrada
  por efetivação da compra Nº {CDCOMPRA}"); se `CDEAN` tiver ao menos um dígito e
  não existir em `prod_barra` (`CDBARRA`), grava o código de barras no produto
  (`InsereCodigoDeBarras`); ao final grava `STCOMPRA = 2`.
- `POST /api/v1/purchases/{purchaseId}/auto-products` (`TAG:2070`) —
  `200 { "id": "...", "linkedItems": n }`. Somente `STCOMPRA = 1`. Reproduz
  `RealizarCadastroProdutoAutomatico`/`InsereProdutoPendente`: para cada item com
  `IDPRODUTO IS NULL` cria o produto pendente (`CTPRODUTO = '1'`, `TPPRODUTO = 2`
  mercadoria, `UNCOMPRA = SGUN`, `NURELACAO` quando > 0, `CDNCM`, `CDCEST`,
  `NUPRECO` quando `VLNOVOPRECOVENDA > 0`, `STPRODUTO = 2` pendente,
  `STESTOQUE = 1`, `CDPRODUTO` sequencial de 6 dígitos, `NMPRODUTO` =
  `DSPRODUTO` limitado a 50 caracteres — `produto.NMPRODUTO` é `varchar(50)` e
  as descrições da NFe chegam a 100 —, com `Produto sem descrição` quando vazio)
  e vincula `compra_item.IDPRODUTO`.

Importação de XML da NFe (`TNFeMapper` + `untcadCompra.btnImportarNfeXMLClick`),
em `NFeXmlParser` (Application) e nos métodos de importação do repositório:

- `POST /api/v1/purchases/import-nfe/preview` (`TAG:2067`) — recebe
  `{ "xml": "<conteúdo do procNFe>" }` (máximo 2.000.000 de caracteres) e
  devolve o resumo sem gravar nada: chave de acesso, nº/série/modelo/data de
  emissão, emitente/destinatário, totais (`totalProducts`, `total`),
  `companyDocumentMatches` (CNPJ do destinatário x `empresa.NUCNPJ` da empresa
  do JWT), `supplier` (fornecedor encontrado por `fornecedor.NUCPFCNPJ`,
  formatado ou só dígitos) ou `null`, `duplicatePurchaseId`/`duplicatePurchaseCode`
  (compra não cancelada com a mesma `DSCHAVENFE`) e os itens (`productId`,
  `productCode`, `productName`, `matchedBy` `ean`/`supplierCode`, `relation`,
  `costPrice`) com `itemsCount`, `matchedItemsCount` e `pendingItemsCount`. XML
  inválido/sem `infNFe`/sem chave de 44 dígitos/sem itens → `400` de validação
  no campo `xml`.
- `POST /api/v1/purchases/import-nfe` (`TAG:2067`) — recebe
  `{ xml, createSupplier, acceptForeignCompany }` e cria a compra em transação:
  `STCOMPRA = 1`, `STIMPORTADA = 1`, `CDCOMPRA` sequencial, `DTCOMPRA` = hoje,
  `DTNF` = `dhEmi` (diferença proposital: o legado deixava a data do
  lançamento), `NUNF`/`DSSERIENF`/`DSCHAVENFE`, `TPCOMPROVANTE = 1`,
  `NUCFOP = 1102`, `DSOBS` = `infCpl`, valores de `total/ICMSTot` (`vBC`,
  `vICMS`, `vICMSDeson` → `VLICMSRETIDO`, `vBCST`, `vST`, `vIPI`, `vFrete`,
  `vSeg`, `vOutro`, `vProd`, `vDesc`, `vNF`); itens de cada `det/prod` com
  `CDPRODFORN` (`cProd`, 30), `DSPRODUTO` (`xProd`, 100), `SGUN` (`uCom`, 5),
  `NUQTD` (`qCom`), `VLUNIT` (`vUnCom`), `VLTOTAL` (`vProd`), `NUCFOP` (`CFOP`),
  `CDEAN` (`cEAN`, ignorando `SEM GTIN`), `CDNCM`, `CDCEST`, CST/bases/alíquotas/
  valores de ICMS (`CST` ou `CSOSN`), IPI, PIS e COFINS,
  `VLNOVOPRECOVENDA`/`NURELACAO` do produto quando vinculado (relação 1 quando
  não há), estoque = primeiro estoque ativo da empresa, produto vinculado por
  `prod_barra.CDBARRA` (escopo da empresa) e, sem EAN, por
  `compra_item.CDPRODFORN` + `compra.IDFORN` (último uso mais recente —
  diferença proposital: o legado usava `LIMIT 1,1`, pulando o mais recente) e
  `compra_fiscal` com `IDCOMPRAFISCAL = UUID_SHORT()`, `STMANIFESTO = 0` e
  `DSXML` = XML enviado. Sem fornecedor cadastrado e `createSupplier = false` →
  `409 PURCHASE_SUPPLIER_NOT_FOUND`; com `createSupplier = true` cadastra
  `endereco`/`fornecedor` (`CDFORN` sequencial, `TPPESSOA` `J`/`F` pelo tamanho
  do documento, `TPFISCAL = 1` como `TPFISCAL_DISTRIBUICAO`, `STFORNEC = 1`) e
  contatos de telefone comercial (`TPCONTATO = 2`) e e-mail (`TPCONTATO = 6`) de
  `enderEmit/fone` e de `emit/email` quando presentes; CNPJ do destinatário
  diferente da empresa e
  `acceptForeignCompany = false` → `409 PURCHASE_FOREIGN_COMPANY_NOT_ACCEPTED`;
  chave já importada → `409 PURCHASE_INVOICE_KEY_IN_USE`; item com quantidade,
  valor unitário ou CFOP não positivos → `400 items`. Retorna `201 { "id": "..." }`.
- `POST /api/v1/purchases/{purchaseId}/manifest` (`TAG:2070`) — recebe
  `{ "status": 1 | 2 }` e grava `compra_fiscal.STMANIFESTO` (`1` manifestada com
  aceite, `2` manifestada sem aceite), como o `stManifestoToStr`; `3` ou outro
  valor → `400 status`; compra cancelada → `409 PURCHASE_NOT_MANIFESTABLE`;
  compra sem linha em `compra_fiscal` → `409 PURCHASE_WITHOUT_FISCAL`; a
  manifestação é apenas o registro local no `compra_fiscal` (não há envio ao
  webservice da SEFAZ — `untLstCompras.btnEfetivarClick` deixava o manifesto de
  aceite como `TODO`/`InsereLog`). `200 { "id": "..." }`. Observação: o
  legado pedia o manifesto de aceite ao efetivar compra não manifestada; no novo
  fluxo a ação fica na aba **Fiscal / NFe** das sublistas.

Diferenças propositais vs legado: escopo de empresa sempre pelo JWT; `LEFT JOIN`
de fornecedor/turno na listagem (compras sem turno não desaparecem);
`UUID_SHORT()` em vez de `GerarUUID()`; a importação de XML usa `NFeXmlParser`
(leitura direta de `nfeProc/NFe/infNFe` com e sem namespace, `procNFe` ou `NFe`)
em vez de `TNFeMapper`, aceita somente `prod`/`imposto` da própria linha (o
legado casava impostos por `cProd` em um `ClientDataSet` e copiava COFINS para
IPI); compras importadas (`STIMPORTADA = 1`) são somente leitura para alteração
(`409 PURCHASE_IMPORTED`); o controle contábil opcional
(`RealizaControleContabil`, `CONTA_IDCONTAESTOQUE`, `planoconta_lanc`/
`planoconta_saldo`) não é executado — por isso o cancelamento de compra
efetivada com lançamento contábil vinculado é bloqueado com
`409 PURCHASE_HAS_ACCOUNTING_ENTRY` em vez de excluir o lançamento; nenhuma
compra real da base atual possui `IDLANC` em `estoquehst` (controle contábil
desligado), então o cancelamento funciona integralmente; campos fiscais por
item além de EAN/NCM/CEST (alíquotas, CST, bases) não são editáveis; preços e
custos não são revertidos ao cancelar (como no legado); `TAG:2069`
(visualizar) e `TAG:2071` (exportar) sem operação correspondente.

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `supplierId`, `shiftId`, `documentType`, `purchasedAt`,
`invoiceDate`, `invoiceNumber`, `invoiceSerie`, `invoiceKey`, `cfop`,
`icmsWithheld`, `icms`, `ipi`, `freight`, `insurance`, `others`, `discount`,
`exemption`, `observation`, `items`, `purchaseId`),
`404 PURCHASE_NOT_FOUND`, `409 PURCHASE_NOT_OPEN`, `409 PURCHASE_IMPORTED`,
`409 PURCHASE_NOT_CANCELLABLE`, `409 PURCHASE_WITHOUT_ITEMS`,
`409 PURCHASE_ITEM_WITHOUT_PRODUCT`, `409 PURCHASE_PRODUCT_NOT_ACTIVE`,
`409 PURCHASE_HAS_ACCOUNTING_ENTRY`, `409 PURCHASE_WRITE_CONFLICT`,
`409 PURCHASE_INVOICE_KEY_IN_USE`, `409 PURCHASE_SUPPLIER_NOT_FOUND`,
`409 PURCHASE_FOREIGN_COMPANY_NOT_ACCEPTED`, `409 PURCHASE_NOT_MANIFESTABLE`,
`409 PURCHASE_WITHOUT_FISCAL`, `400` de validação em `xml`/`status`,
`400 PURCHASE_REFERENCE_MISSING`, `503 PURCHASE_DIRECTORY_UNAVAILABLE` e
`503 PURCHASE_WRITE_UNAVAILABLE`.

## Classificações de produtos (Manager, cadastros)

Implementado sem homologação com o legado. Referências:
`untlstprod_grupo.pas/.dfm`, `untcadProdGrupo.pas/.dfm`,
`untLstDepartamentos.pas/.dfm`, `untCadDepartamento.pas/.dfm`,
`untLstMarcas.pas/.dfm`, `untCadMarca.pas/.dfm`,
`Servicos\untServicoDepartamento.pas`, `Servicos\untServicoMarca.pas`,
`gAgilium.pas` (`gerarCDGRUPO`) e tags do `untmodprinc.pas`: grupos (área
`2300`) `TAG:2012` incluir, `TAG:2013` excluir, `TAG:2014` visualizar,
`TAG:2015` alterar e `TAG:2018` exportar; departamentos (área `5100`)
`TAG:2176`/`TAG:2177`/`TAG:2178`/`TAG:2179`/`TAG:2180`; marcas (área `5200`)
`TAG:2182`/`TAG:2183`/`TAG:2184`/`TAG:2185`/`TAG:2186`.

Todas as consultas e escritas usam a empresa do JWT. O código sequencial
(`CDGRUPO`, `CDDEP`, `CDMARCA`) é `MAX(CAST(CD... AS UNSIGNED)) + 1` por
`IDEMPRESA`, formatado com 6 dígitos, como os geradores legados; subgrupos não
possuem código (`prod_subgrupo` não tem `CD`). O status é `0`/`1` (padrão `1`
no insert, como o `AfterInsert` legado). Não há checagem de nome duplicado — o
legado também não validava (`mCampoChave` era apenas log).

Leitura (exige `TAG:1011`):

- `GET /api/v1/products/groups` — paginação, filtros `search` (`NMGRUPO`,
  `CDGRUPO`) e `status`; ordem `NMGRUPO` (legado); `productCount` por grupo.
- `GET /api/v1/products/groups/{groupId}` — detalhe do grupo com `productCount`
  e `subGroupCount`.
- `GET /api/v1/products/groups/{groupId}/subgroups` — subgrupos do grupo da
  empresa (`prod_subgrupo`), ordem `NMSUBGRUPO` (legado), com `productCount`.
- `GET /api/v1/products/departments` e `/departments/{departmentId}` — ordem
  `CDDEP`, `productCount`; `GET /api/v1/products/brands` e `/brands/{brandId}` —
  ordem `CDMARCA`, `productCount`.
- `GET /api/v1/products/lookups` agora devolve também `groups` (`{ id, name }`)
  e `subGroups` (`{ id, groupId, name }`) ativos da empresa, para os combos do
  cadastro de produtos.

Escrita:

- Grupos: `POST /api/v1/products/groups` (`TAG:2012`, `201 { "id": "..." }`),
  `PUT /api/v1/products/groups/{groupId}` (`TAG:2015`, `200`),
  `DELETE /api/v1/products/groups/{groupId}` (`TAG:2013`, `204`).
- Subgrupos: `POST/PUT/DELETE /api/v1/products/groups/{groupId}/subgroups[/{subGroupId}]`
  usando `TAG:2015` (o legado não tem permissão própria de subgrupo; inserir e
  renomear/ativar ficam na sublista do grupo, sob a permissão de alterar).
- Departamentos: `POST /api/v1/products/departments` (`TAG:2176`),
  `PUT`/`DELETE .../{departmentId}` (`TAG:2179`/`TAG:2177`).
- Marcas: `POST /api/v1/products/brands` (`TAG:2182`), `PUT`/`DELETE
  .../{brandId}` (`TAG:2185`/`TAG:2183`).

Validação: `name` obrigatório (grupo 50, subgrupo 50, departamento 50, marca 30
— `prod_marca.NMMARCA` é `varchar(30)`), `status` `0`/`1`.

Regras de exclusão (equivalentes aos `PodeExcluir` legados, checadas antes do
`DELETE`): grupo bloqueado quando existe produto (`produto.IDGRUPO`) ou subgrupo
(`prod_subgrupo.IDGRUPO`) → `409 PRODUCT_GROUP_IN_USE`; subgrupo bloqueado quando
existe produto (`produto.IDSUBGRUPO`) → `409 PRODUCT_SUBGROUP_IN_USE`;
departamento bloqueado quando existe produto (`produto.IDDEP`) →
`409 PRODUCT_DEPARTMENT_IN_USE`; marca bloqueada quando existe produto
(`produto.IDMARCA`) → `409 PRODUCT_BRAND_IN_USE`.

Diferenças propositais: `TAG:2014`, `TAG:2178`, `TAG:2184` (visualizar) e
`TAG:2018`, `TAG:2180`, `TAG:2186` (exportar) sem operação correspondente
(leitura usa `TAG:1011`); `prod_subgrupo` não tem `IDEMPRESA` (escopo pelo grupo)
e `prod_grupo` usa `STATIVO` (não `STGRUPO`); exclusão de grupo também é
bloqueada por subgrupos existentes (o legado sempre permitia excluir).

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `name`, `groupId`, `subGroupId`, `departmentId`, `brandId`,
`value` p/ MySQL 1406), `404 PRODUCT_GROUP_NOT_FOUND` /
`PRODUCT_SUBGROUP_NOT_FOUND` / `PRODUCT_DEPARTMENT_NOT_FOUND` /
`PRODUCT_BRAND_NOT_FOUND`, `409` de in-use (acima) e
`409 PRODUCT_CLASSIFICATION_WRITE_CONFLICT`, `400
PRODUCT_CLASSIFICATION_REFERENCE_MISSING`, `503 PRODUCT_CLASSIFICATION_UNAVAILABLE`
e `503 PRODUCT_CLASSIFICATION_WRITE_UNAVAILABLE`.

## Motivos de devolução (Manager, cadastros)

Implementado sem homologação com o legado. Referências: `untLstMotDev.pas/.dfm`,
`untCadMotDev.pas/.dfm`, `Servicos\untServicoDevolucao.pas`, `globais.pas`
(`GerarUUID` = `SELECT uuid_short()`) e tags da área `4700` do
`untmodprinc.pas`: `TAG:2151` (incluir), `TAG:2152` (excluir), `TAG:2153`
(visualizar), `TAG:2154` (alterar) e `TAG:2155` (exportar).

`motivo_devolucao` é escopada pela empresa (`IDEMPRESA`): `IDMOTDEV` é `bigint`
gerado por `SELECT UUID_SHORT()` (como o `BeforePost` legado), `DSMOTDEV`
`varchar(50)` e `STMOTDEV` `int` (`0`/`1`, padrão `1` no insert). Diferente dos
demais cadastros, o legado não possui código sequencial (`CD`) para motivos.

Leitura (exige `TAG:1011`):

- `GET /api/v1/returns/reasons` — paginação, filtros `search` (`DSMOTDEV`) e
  `status` (`0`/`1`); ordem `DSMOTDEV` (legado); `returnCount` = quantidade de
  devoluções vinculadas (`devolucao.IDMOTDEV`).
- `GET /api/v1/returns/reasons/{reasonId}` — detalhe do motivo.

Escrita:

- `POST /api/v1/returns/reasons` (`TAG:2151`) — `201 { "id": "..." }`.
- `PUT /api/v1/returns/reasons/{reasonId}` (`TAG:2154`) — `200 { "id": "..." }`.
- `DELETE /api/v1/returns/reasons/{reasonId}` (`TAG:2152`) — `204`; bloqueia com
  `409 RETURN_REASON_IN_USE` quando existe devolução com o motivo (a FK
  `FKDEV_MOTDEV` do legado é `ON DELETE NO ACTION` e o `PodeExcluir` legado
  sempre retornava `true`, deixando a exclusão falhar no banco).

Validação: `name` obrigatório com até 50 caracteres, `status` `0`/`1`.

Diferenças propositais: o legado exibia `Sim`/`Não` para `STMOTDEV`; a API e o
frontend usam `Ativo`/`Inativo` (`1`/`0`), como os demais cadastros; a exclusão é
bloqueada amigavelmente por uso em devoluções; `TAG:2153` (visualizar) e
`TAG:2155` (exportar) sem operação correspondente.

## Pontos de venda — PDV (Manager, cadastros e recursos)

Implementado sem homologação com o legado. Referências: `untLstPdv.pas/.dfm`,
`untCadPdv.pas/.dfm`, `Servicos\untServicoPdv.pas`, `gAgilium.pas`
(`gerarCDPDV`), `PDV\UntConfig.pas` (periféricos e balança) e tags do
`untmodprinc.pas` (área `4100`): `TAG:2121` incluir, `TAG:2122` excluir,
`TAG:2123` visualizar, `TAG:2124` alterar, `TAG:2125` exportar e `TAG:2126`
desassociar PDV.

`pdv` é escopada pela empresa (`IDEMPRESA`): `IDPDV` é `bigint` por
`SELECT UUID_SHORT()` (como o `GerarUUID` legado) e `CDPDV` é a sequência de 6
dígitos da empresa (`MAX(CAST(CDPDV AS UNSIGNED)) + 1`, `gerarCDPDV`), usada só
quando o código não é informado. `STPDV` é `1` Ativo / `0` Inativo (padrão `1`
no insert, como o `AfterInsert` legado). O cadastro guarda ainda o estoque do
caixa (`IDESTOQUE`), a máquina ocupante (`NMMAQUINA`, associada pela estação do
PDV, somente leitura na API nova), o certificado digital (`DSCAMINHO_CERT`,
`DSSENHA_CERT`) e os periféricos gravados pelo `UntConfig` do PDV
(`NMIMPRESSORA`, `DSPORTAIMPRESSORA`, `STGAVETA`, `CDMODELOBAL`,
`CDHANDSHAKEBAL`, `CDPARITYBAL`, `CDSERIALSTOPBITBAL`, `NUDATABITBAL`,
`NUBAUDRATEBAL`, `DSPORTABAL`).

Leitura (exige `TAG:1011`):

- `GET /api/v1/pdvs` — paginação, filtros `search` (`CDPDV`, `DSPDV` e
  `E.DSESTOQUE`, como o `ConfigPesq` legado) e `status` (`0`/`1`); ordem `DSPDV`
  (legado). `LEFT JOIN estoque` (o legado usava `INNER JOIN`), com `stockName`,
  `machineName` e `certificatePath`.
- `GET /api/v1/pdvs/{pdvId}` — detalhe com estoque, máquina, caminho do
  certificado, `hasCertificatePassword` e os campos de periféricos/balança. A
  senha do certificado **não** é devolvida: o `SELECT` traz apenas o indicador
  (`CASE WHEN P.DSSENHA_CERT IS NULL OR P.DSSENHA_CERT = '' THEN 0 ELSE 1 END`).
- `GET /api/v1/pdvs/lookups` — estoques da empresa (`estoque`, ordem
  `DSESTOQUE`, `{ id, name }`).

Escrita:

- `POST /api/v1/pdvs` (`TAG:2121`) — `201 { "id": "..." }`. Campos: `code`
  (opcional, 1 a 6 dígitos; vazio/ausente gera a sequência da empresa; duplicado
  por empresa → `409 PDV_CODE_IN_USE`), `name` (obrigatório, 50), `status`
  (`0`/`1`, padrão `1`), `stockId` (obrigatório, estoque da empresa → `400
  stockId`), `certificatePath` (255), `certificatePassword` (30), `printerName`
  (100), `printerPort` (20), `usesDrawer` (`0`/`1`), `scaleModel`,
  `scaleHandshake`, `scaleParity`, `scaleStopBits` (índices `-1..99`, padrão
  `-1`), `scaleDataBits` (`0..32`, padrão `0`), `scaleBaudRate` (`0..1.000.000`,
  padrão `0`) e `scalePort` (20). `IDPDV = UUID_SHORT()`, `NMMAQUINA = NULL`.
- `PUT /api/v1/pdvs/{pdvId}` (`TAG:2124`) — `200 { "id": "..." }`. Regrava o
  registro; `code` ausente mantém o código atual. Senha do certificado:
  `null` mantém a senha armazenada (`CASE WHEN @updatePassword = 0 THEN
  DSSENHA_CERT ELSE @certificatePassword END`), `""` limpa e um valor substitui.
- `DELETE /api/v1/pdvs/{pdvId}` (`TAG:2122`) — `204`; bloqueia com `409
  PDV_IN_USE` quando há `caixa` ou `pedido` com o PDV (FKs `FK_CAIXA_PDV` e
  `FKPEDIDO_PDV`).
- `POST /api/v1/pdvs/{pdvId}/detach-machine` (`TAG:2126`, "Desassociar PDV") —
  `200 { "id": "..." }`; reproduz `DesassociarMaquinaPDV` (`UPDATE pdv SET
  NMMAQUINA = NULL`). Sem máquina associada → `409 PDV_MACHINE_NOT_ASSOCIATED`
  ("O PDV selecionado já está desassociado.").

Regra herdada do `UntConfig.btngravarClick`: `usesDrawer = 1` exige
`printerPort` preenchido — a API responde `400 printerPort` ("Printer port is
required when the cash drawer is enabled.") e o formulário repete a mensagem
legada.

Diferenças propositais: a senha do certificado nunca é lida para a resposta (só
o indicador `hasCertificatePassword`, e a escrita usa `null`/`""`/valor); o
limite de PDVs da licença (`ServLicenca.getQtdPDVs`, checado no `btninserirClick`
legado) não é aplicado porque não há licenciamento na API nova; `code` duplicado
passa a ser bloqueado (o legado não validava); o estoque passa a ser obrigatório
e validado na empresa; `LEFT JOIN` no lugar de `INNER JOIN` no estoque; o
cadastro não altera `NMMAQUINA` (a associação é da estação do PDV, como no
`DefinirMaquinaPDV`); `TAG:2123` (visualizar) e `TAG:2125` (exportar) sem
operação correspondente; a lista não exibe o caminho do certificado em coluna
própria (o dado continua no detalhe).

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `pdvId`, `code`, `name`, `stockId`, `certificatePath`,
`certificatePassword`, `printerName`, `printerPort`, `usesDrawer`,
`scaleModel`, `scaleHandshake`, `scaleParity`, `scaleStopBits`, `scaleDataBits`,
`scaleBaudRate`, `scalePort`, `value` p/ MySQL 1406), `404 PDV_NOT_FOUND`,
`409 PDV_IN_USE`, `409 PDV_CODE_IN_USE`, `409 PDV_MACHINE_NOT_ASSOCIATED`,
`409 PDV_WRITE_CONFLICT`, `400 PDV_REFERENCE_MISSING`, `503 PDV_UNAVAILABLE` e
`503 PDV_WRITE_UNAVAILABLE`.

## Moedas (Manager, cadastros)

Implementado sem homologação com o legado. Referências: `untLstMoeda.pas/.dfm`,
`untCadMoeda.pas/.dfm`, `Servicos\untServicoMoeda.pas`, `gAgilium.pas`
(`gerarCDMoeda`) e tags do `untmodprinc.pas` (área `4200`): `TAG:2128` incluir,
`TAG:2129` excluir, `TAG:2130` visualizar, `TAG:2131` alterar e `TAG:2132`
exportar.

`moeda` é escopada pela empresa (`IDEMPRESA`): `IDMOEDA` é `bigint` por
`SELECT UUID_SHORT()` (como o `GerarUUID` legado) e `CDMOEDA` é a sequência de 6
dígitos da empresa (`MAX(CAST(CDMOEDA AS UNSIGNED)) + 1`, `gerarCDMoeda`), usada
só quando o código não é informado. Campos: `DSMOEDA` (50), `STMOEDA` (`1`
Ativo / `0` Inativo, padrão 1), `TPDOCFISCAL` (`1` Todos / `2` NFC-e / `3`
NF-e), `TPMOEDA` (tipos do `TpMoedaToStr`: `1` Dinheiro, `2` Cheque, `3` Cartão
de Crédito, `4` Cartão de Débito, `5` Crédito Loja, `10` Vale, `11` Vale
Refeição, `12` Vale Presente, `13` Vale Combustível, `14` Duplicata Mercantil,
`15` Boleto Bancário, `16` Depósito Bancário, `17` Pagamento Instantâneo, `18`
Transferência Bancária, `19` Programa de Fidelidade e `99` Outros), `PCTAXA`
("Taxa Adm. %", opcional), `STTROCO` (`1` Permite Troco / `0` Não Permite
Troco), `COR_BOTAO`/`COR_FONTE` (cores do botão do PDV) e `TECLA_ATALHO`.

Cores: a API expõe e aceita `#RRGGBB`; o repositório converte na leitura tanto
os nomes do Delphi (`clGreen` → `#008000`, `clBtnFace` → `#f0f0f0`, …) quanto o
formato hexadecimal do `ColorToString` (`$00BBGGRR` → `#RRGGBB`) e grava
`$00BBGGRR`, formato que o `StringToColor` legado aceita — diferença proposital:
o alias nomeado (`clGreen`) passa a ser gravado como hexadecimal. Valores
ausentes ou não reconhecidos caem nos padrões `#f0f0f0` (botão) e `#000000`
(fonte).

Leitura (exige `TAG:1011`):

- `GET /api/v1/currencies` — paginação, filtros `search` (`DSMOEDA`, `CDMOEDA`)
  e `status` (`0`/`1`); ordem `DSMOEDA` (legado); devolve código, descrição,
  situação, tipo de documento fiscal, tipo de moeda, taxa, situação de troco,
  tecla de atalho e as duas cores em `#RRGGBB`.
- `GET /api/v1/currencies/{currencyId}` — detalhe da moeda.

Escrita:

- `POST /api/v1/currencies` (`TAG:2128`) — `201 { "id": "..." }`.
- `PUT /api/v1/currencies/{currencyId}` (`TAG:2131`) — `200 { "id": "..." }`;
  `code` ausente mantém o código atual.
- `DELETE /api/v1/currencies/{currencyId}` (`TAG:2129`) — `204`; bloqueia com
  `409 CURRENCY_IN_USE` quando a moeda é referenciada em `caixa_moeda`,
  `venda_moeda`, `pedido_pagamento`, `tmp_venda_moeda`, `moeda_sitemercado` ou
  `pedido_pagamento_sitemercado` (o `PodeExcluir` legado era vazio e a exclusão
  direta falharia nas FKs).

Regras: `name` obrigatório (50), `code` opcional com 1 a 6 dígitos e único por
empresa (`409 CURRENCY_CODE_IN_USE`), `status`/`changeStatus` `0`/`1` (padrão
1), `documentType` `1..3` (padrão 1), `type` na lista suportada (padrão 1),
`rate` opcional entre 0 e 100, `shortcutKey` opcional restrita à lista legada
(`F2`, `F3`, `F4`, `F7`, `F8`, `F9`, `F11`, `Ctrl+1..9`, `Ctrl+0`; normalizada
para a forma canônica) e única por empresa — reproduz `TeclaDeAtalhoEmUso`:
conflito devolve `409 CURRENCY_SHORTCUT_IN_USE` com `currency` igual à descrição
da moeda que já usa a tecla ("A tecla de atalho X já está em uso pela moeda Y"),
como a mensagem legada. `buttonColor`/`fontColor` aceitam apenas `#RRGGBB`
(padrões quando ausentes).

Diferenças propositais: `TAG:2130` (visualizar) e `TAG:2132` (exportar) sem
operação; código duplicado bloqueado (o legado não validava); `DSMOEDA` é
gravada com `Trim` (a base atual tem `" GET NET"` com espaço à esquerda);
`PCTAXA` limitada a `0..100` (o legado não validava); as cores nomeadas do
Delphi são normalizadas para `$00BBGGRR`; o mapeamento `moeda_sitemercado`
(SiteMercado) não é editado por esta API.

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `currencyId`, `code`, `name`, `documentType`, `type`, `rate`,
`changeStatus`, `shortcutKey`, `buttonColor`, `fontColor`, `value` p/ MySQL
1406), `404 CURRENCY_NOT_FOUND`, `409 CURRENCY_IN_USE`,
`409 CURRENCY_CODE_IN_USE`, `409 CURRENCY_SHORTCUT_IN_USE`,
`409 CURRENCY_WRITE_CONFLICT`, `400 CURRENCY_REFERENCE_MISSING`,
`503 CURRENCY_UNAVAILABLE` e `503 CURRENCY_WRITE_UNAVAILABLE`.

## Funcionários (Manager, cadastros e recursos)

Implementado sem homologação com o legado. Referências:
`untLstFuncionario.pas/.dfm`, `untCadFuncionarios.pas/.dfm`,
`Servicos\untServicoFuncionario.pas`, `gAgilium.pas` (`gerarCDFUNC`,
`IDFUNC = uuid_short`) e tags do `untmodprinc.pas` (área `2600`): `TAG:2032`
incluir, `TAG:2033` excluir, `TAG:2034` visualizar, `TAG:2035` alterar, `TAG:2036`
exportar e `TAG:2043` autorizar empresas.

`funcionario` é escopada pela empresa (`IDEMPRESA`): `IDFUNC` é `bigint` por
`SELECT UUID_SHORT()` e `CDFUNC` é a sequência de 6 dígitos da empresa
(`MAX(CAST(CDFUNC AS UNSIGNED)) + 1`, `gerarCDFUNC`), usada só quando o código
não é informado. Campos: `NMFUNC` (50), `STFUNC` (`1` Ativo / `0` Inativo,
padrão 1), `NUTURNO` (`1` Diurno / `2` Noturno, padrão 1), `STNOTURNO` ("É
Noturno", `0`/`1`), `TPFUNCAO` (`1` Usuário Padrão / `2` Entregador, padrão 1),
`NUCPF` (15), `NURG` (20), `DSRFID` (50), `DTADM`/`DTDEM` (datas), `IDUSUARIO`
(vínculo com `ca_usuarios`) e `IDENDERECO` (endereço único em `endereco`). A lista
também traz o usuário (`ca_usuarios.usuario`), o perfil de acesso
(`ca_perfis.descricao`) e o nome da empresa (`empresa`).

Endereço: 1 para 1 com o funcionário. Na leitura são devolvidos `ENDER`, `NUM`,
`COMPL`, `BAIRRO`, `CEP`, `CIDADE`, `UF`, `PAIS`, `IBGE` e `DSPTREF`. Na
gravação o objeto `address` é opcional — `null` (ou todos os campos vazios) não
cria nem altera endereço; quando informado, `street` é obrigatório e o endereço é
atualizado no mesmo `IDENDERECO` (ou incluído em um novo, com `IDENDERECO` próprio
por `UUID_SHORT()`). Datas são tratadas como `DateOnly` (`yyyy-MM-dd`) e gravadas
com `MySqlDbType.Date` nas colunas `datetime` legadas.

Leitura (exige `TAG:1011`):

- `GET /api/v1/employees` — paginação, filtros `search` (`NMFUNC`, `CDFUNC`,
  `NUCPF`, `DSRFID`) e `status` (`0`/`1`); ordem `CDFUNC` (legado); devolve
  código, nome, situação, turno, documento (CPF), código RFID, usuário, perfil e
  empresa.
- `GET /api/v1/employees/lookups?employeeId=` — usuários de acesso disponíveis
  para vínculo: somente os `ca_usuarios` que não estão vinculados a outro
  funcionário da empresa (`NOT EXISTS` em `funcionario`), incluindo o próprio
  usuário quando `employeeId` é informado.
- `GET /api/v1/employees/{employeeId}` — detalhe com turno noturno, tipo de
  funcionário, CPF, RG, datas, RFID, usuário, perfil e endereço.

Escrita:

- `POST /api/v1/employees` (`TAG:2032`) — `201 { "id": "..." }`; sem código gera
  `CDFUNC` por empresa; o endereço é criado quando informado.
- `PUT /api/v1/employees/{employeeId}` (`TAG:2035`) — `200 { "id": "..." }`;
  `code` ausente ou vazio mantém o código atual; o endereço é atualizado no mesmo
  `IDENDERECO` (ou criado quando o funcionário ainda não tem endereço).
- `DELETE /api/v1/employees/{employeeId}` (`TAG:2033`) — `204`; bloqueia com
  `409 EMPLOYEE_IN_USE` quando o funcionário é referenciado em `caixa` ou
  `pedido` (o `PodeExcluir` legado era vazio e a exclusão direta falharia nas
  FKs). O `endereco` do funcionário é removido junto (com o legado), mas somente
  quando não estiver referenciado em `empresa`, `cliente` (os quatro campos de
  endereço), `fornecedor`, `funcionario` ou `pedido`; caso contrário permanece.

Regras: `name` obrigatório (50, gravado com `Trim`), `code` opcional com 1 a 6
dígitos e único por empresa (`409 EMPLOYEE_CODE_IN_USE`), `status` `0`/`1`
(padrão 1), `shift` `1`/`2` (padrão 1), `nightShift` `0`/`1` (padrão 0), `role`
`1`/`2` (padrão 1), `cpf` (15), `rg` (20), `rfidCode` (50), `hiredAt`/`dismissedAt`
opcionais com `dismissedAt >= hiredAt` (regra nova), `userId` opcional positivo,
existente em `ca_usuarios` (`400 userId`) e não vinculado a outro funcionário da
empresa (`409 EMPLOYEE_USER_IN_USE`). Endereço: `street` 90 (obrigatório quando
há endereço), `number` 20, `complement` 40, `district` 75, `zipCode` 9, `city`
65, `state` 2, `country` 30, `reference` 100 e `ibge` inteiro não negativo.

Diferenças propositais: `TAG:2034` (visualizar) e `TAG:2036` (exportar) sem
operação; `TAG:2043` (autorizar empresas) é atendida pela rota já existente
`PUT /api/v1/users/{id}/companies`, não por esta API de funcionários; o botão
legado `btCadUsuario`, que criava o usuário em `ca_usuarios` com senha
`MD5('123456')`, **não** é reproduzido (criação de usuário e senha fica nas
rotas de usuários); `CDFUNC` duplicado é bloqueado (o legado não validava);
`TPFUNCAO`/`STNOTURNO` nulos no legado são lidos como `0` e o cliente assume os
padrões `role 1`/`shift 1`; `NMFUNC` e os campos de endereço são gravados com
`Trim`; CPF, RG, RFID, datas e endereço continuam opcionais; a regra
`dismissedAt >= hiredAt` é nova; a exclusão do endereço é condicional (o legado
apagava direto).

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `employeeId`, `code`, `name`, `shift`, `nightShift`, `role`,
`cpf`, `rg`, `rfidCode`, `hiredAt`, `dismissedAt`, `userId`, `address.street`,
`address.number`, `address.complement`, `address.district`, `address.zipCode`,
`address.city`, `address.state`, `address.country`, `address.reference`,
`address.ibge`, `value` p/ MySQL 1406), `404 EMPLOYEE_NOT_FOUND`,
`409 EMPLOYEE_IN_USE`, `409 EMPLOYEE_CODE_IN_USE`,
`409 EMPLOYEE_USER_IN_USE`, `409 EMPLOYEE_WRITE_CONFLICT`,
`400 EMPLOYEE_REFERENCE_MISSING`, `503 EMPLOYEE_UNAVAILABLE` e
`503 EMPLOYEE_WRITE_UNAVAILABLE`.

## Caixas e turnos (Manager, consulta e recursos)

Implementado sem homologação com o legado. Referências:
`untLstCaixa.pas/.dfm`, `untLstTurno.pas/.dfm`,
`Servicos\untServicoCaixa.pas`, `Servicos\untServicoVenda.pas` e tags do
`untmodprinc.pas` (área `3100`): `TAG:2156` abrir Caixas, `TAG:2157` exportar
caixas, `TAG:2158` correção de moedas; `TAG:2064` abrir Histórico de Turnos e
`TAG:2065` exportar turnos.

`caixa` é escopado pela empresa (`IDEMPRESA`) e a consulta usa sempre a empresa do
JWT; o legado não tem cadastro de caixa (o registro nasce do PDV), apenas a lista
com sublistas. `STCAIXA` `1` Aberto / `0` Fechado (`stCaixaToStr`); `SQCAIXA` é o
número sequencial do caixa. A lista legada usa `INNER JOIN turno`, `pdv` e
`funcionario` e ordena por `SQCAIXA DESC, NMFUNC`.

Leitura (exige `TAG:1011` e as claims do ator; sem elas, `403
ACTOR_NOT_IDENTIFIED`):

- `GET /api/v1/cash-registers` — paginação (`page`/`pageSize`, padrão 20, máximo
  100), `status` (`open`/`closed`/`all`) e busca `search` sobre número do caixa,
  ponto de venda (`pdv.DSPDV`) e operador (`funcionario.NMFUNC`); devolve
  `número`, `status` (`open`/`closed`), `operatorName`, `shiftNumber` (`NUTURNO`),
  `pointOfSaleName`, `openedAt`, `openingAmount`, `closedAt` e `closingAmount`.
- `GET /api/v1/cash-registers/{id}` — um caixa da empresa.
- `GET /api/v1/cash-registers/{id}/sales` — vendas do caixa (`venda` + `cliente`),
  ordem `SQVENDA`; `status` `active`/`cancelled` (`STVENDA` 1/0).
- `GET /api/v1/cash-registers/{id}/movements` — movimentações (`caixa_mov`), com
  `type` `sangria`/`suprimento` (`TPMOV` 1/2) e `status` `active`/`cancelled`
  (`STMOV` 1/0).
- `GET /api/v1/cash-registers/{id}/coins` — moedas do caixa (`caixa_moeda` +
  `moeda.DSMOEDA` + `ca_usuarios.nome` da correção), ordem
  `VLMOEDAORIGINAL DESC` (legado); `correctedAmount` vem `null` quando
  `VLMOEDACORRECAO` ainda não foi preenchido (8.286 das 8.290 linhas da base).
- `GET /api/v1/shifts` — turnos da empresa (`turno` + `empresa` + `ca_usuarios`
  de abertura/fechamento), ordem `DTHRINI DESC, DTHRFIM DESC`; filtros `search`
  (empresa, usuários, observação, número), `dateFrom`/`dateTo` (`DTTURNO`,
  `yyyy-MM-dd`) e paginação.

As três sublistas do caixa são paginadas (`page`/`pageSize`, padrão 50, máximo
100) — diferença proposital em relação ao legado, que carregava tudo — e
verificam que o caixa pertence à empresa antes de consultar (`404
CASH_REGISTER_NOT_FOUND`).

Caixa **aberto** costuma ter `movements` e `coins` vazios, e isso é paridade com o
legado: `Servicos\untServicoCaixa.pas` → `FecharCaixa` só insere `caixa_moeda` no
fechamento (agregando `venda_moeda` por `IDMOEDA`) e `caixa_mov` só recebe linhas
de `RealizarSangria`/`RealizarSuprimento`. Na base atual os 4 caixas abertos
(`SQCAIXA` 2392, 2391, 2390 e 1047) têm vendas, mas 0 linhas em `caixa_mov` e 0 em
`caixa_moeda`; a tela do Manager explica o vazio por aba em vez de deixar a grade
em branco.

`closingAmount` reproduz o `cdslistaVLFECHGetText` legado: para caixa fechado é
`VLFECH`; para caixa aberto é o saldo corrente (`VLABT + Σ VLTOTAL das vendas
ativas + Σ suprimentos ativos − Σ sangrias ativas`, como `getSaldoCaixa`).

Escrita do turno (recurso novo no Manager, regras de `untServicoTurno.pas`,
`untFecharTurno.pas/.dfm`):

- `GET /api/v1/shifts/open` — turno aberto da empresa (`DTHRFIM IS NULL`), com as
  mesmas colunas de `GET /api/v1/shifts`; exige `TAG:1011` + claims do ator.
  Responde `404 SHIFT_NOT_OPEN` quando não há turno aberto.
- `POST /api/v1/shifts/open` — abre o turno do usuário logado (`CanOpenShifts`,
  `TAG:2135`): grava `IDTURNO` (`UUID_SHORT()`), `IDUSUARIOINI` (claim `sub`),
  `DTTURNO = CURDATE()`, `NUTURNO = COALESCE(MAX(NUTURNO), 0) + 1` do dia/empresa
  (`SELECT ... FOR UPDATE` na checagem de turno aberto) e `DTHRINI = NOW()`.
  `201` com `{ id, number }`; `409 SHIFT_ALREADY_OPEN` se a empresa já tem turno
  aberto (no legado `AbrirTurno` só prossegue quando `getIdTurnoAberto = -1`).
- `POST /api/v1/shifts/{shiftId}/close` — fecha o turno do corpo
  `{ observations }` (`CanCloseShifts`, `TAG:2136`): grava `IDUSUARIOFIM` (claim
  `sub`), `DTHRFIM = NOW()` e `DSOBS` (máx. 255 caracteres, como o `mmDsObs` do
  `untFecharTurno`), validando que o turno pertence à empresa. `200` com
  `{ id, number }`; `404 SHIFT_NOT_FOUND` (turno inexistente ou de outra empresa);
  `409 SHIFT_ALREADY_CLOSED` (`DTHRFIM` preenchido); `409 SHIFT_HAS_OPEN_CASH`
  quando existe caixa com `(STCAIXA = 1 OR DTHRFECH IS NULL)` no turno/empresa
  (`ExisteCaixaAberto`).

Diferenças propositais: `TAG:2156`/`2157`/`2064`/`2065`/`2158` seguem sem
operação de escrita (a leitura continua na política interina `TAG:1011`); abrir e
fechar **caixa** permanecem exclusivos da PDV API (`/api/v1/pdv/caixa/...`), pois
no Manager legado esses botões estavam inertes (o `mnAbrirCaixa` não tinha handler
e o `mnFecharCaixa` só reabria a aba de vendas); o **turno**, que no legado tinha
tela própria (`untFecharTurno`) e serviço (`untServicoTurno`), passa a abrir e
fechar também no Manager, enquanto a PDV API mantém o fluxo do operador
(`/api/v1/pdv/turno/abrir|fechar`, `TAG:2135`/`2136`) — as duas rotas gravam os
mesmos campos e podem ser usadas de forma intercambiável; a busca é um campo único
com `LIKE` (o legado tinha filtro por campo, inclusive período de abertura e
fechamento, que entrou como `dateFrom`/`dateTo` apenas nos turnos).

Correção de moedas do caixa (`TAG:2158` "Realizar Correção de Moedas", botão
`btnRealizarCorrecao` da aba Moedas do `untLstCaixa` e modal
`untCaixaCorrecaoMoeda.pas/.dfm` "Correção de Fechamento de Moeda"):

- `POST /api/v1/cash-registers/{id}/coins/{coinId}/correction` —
  `CanCorrectCashRegisterCoins`, corpo `{ correctedAmount }`. Grava, na linha de
  `caixa_moeda` do caixa/empresa, `VLMOEDACORRECAO = @correctedAmount`,
  `IDUSUARIOCORRECAO` (claim `sub`) e `DTHRCORRECAO = NOW()` — exatamente os
  campos que o `btngravarClick` do modal legado atribuía antes do `ApplyUpdates`
  do `cdsMoedas`. Responde `200` com a moeda atualizada (mesmas colunas da
  sublista: `id`, `currencyName`, `originalAmount`, `correctedAmount`,
  `correctionUserName`, `correctedAt`), `404 CASH_REGISTER_NOT_FOUND` (caixa
  inexistente ou de outra empresa), `404 CASH_COIN_NOT_FOUND` (moeda que não
  pertence ao caixa), `409 CASH_WRITE_CONFLICT`,
  `400 CASH_REFERENCE_MISSING` e `503 CASH_WRITE_UNAVAILABLE`; a checagem de
  existência e o `UPDATE` rodam na mesma transação (`SELECT ... FOR UPDATE`).
- Regras novas (o legado não validava nada): `correctedAmount` é obrigatório,
  não pode ser negativo nem exceder `999999999.99`, e é arredondado para 2 casas
  (`MidpointRounding.AwayFromZero`) — a coluna é `double` e o Delphi aceitava
  qualquer valor.
- Como no legado, a correção não exige caixa fechado (`btnRealizarCorrecaoClick`
  só verificava se a aba de moedas tinha registros) e só altera `caixa_moeda` —
  `caixa.VLFECH`, as vendas e o `closingAmount` da lista não mudam.

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `dateFrom`, `dateTo`, `cashRegisterId`, `coinId`, `shiftId`,
`observations`, `correctedAmount`), `404 CASH_REGISTER_NOT_FOUND`,
`404 CASH_COIN_NOT_FOUND`, `404 SHIFT_NOT_OPEN`,
`404 SHIFT_NOT_FOUND`, `409 SHIFT_ALREADY_OPEN`, `409 SHIFT_ALREADY_CLOSED`,
`409 SHIFT_HAS_OPEN_CASH`, `409 SHIFT_WRITE_CONFLICT`, `409 CASH_WRITE_CONFLICT`,
`400 SHIFT_REFERENCE_MISSING`, `400 CASH_REFERENCE_MISSING`,
`503 CASH_DIRECTORY_UNAVAILABLE`, `503 CASH_WRITE_UNAVAILABLE` e
`503 SHIFT_WRITE_UNAVAILABLE`.

## Contas a pagar e receber (Manager, revisão de paridade com o legado)

Revisão do quarto trimestre de 2026 sobre os slices de contas a pagar/receber
(`untLstContasPagar.pas`, `untCadContasPagar.pas`, `untServicoContasPagar.pas`,
`untLstContasReceber.pas`, `untCadContasReceber.pas`,
`untServicoContasReceber.pas`, `Servicos\untServicoPlanoConta.pas`,
`untMultipContasPagar.pas`):

- Escopo por empresa: `GET /api/v1/payables`, `GET /api/v1/receivables`,
  `GET .../{id}` e todas as escritas exigem as claims do ator (`403
  ACTOR_NOT_IDENTIFIED` sem `sub`/`company_id`) e filtram/validam
  `IDEMPRESA = @companyId` (`c.IDEMPRESA` no legado). Registro de outra empresa
  responde `404 FINANCE_ENTRY_NOT_FOUND`.
- Ordenação: `ORDER BY c.DTVENC DESC, <parceiro>, c.PARCINI, c.ID...` — de volta à
  ordenação legada (`order by c.dtvenc desc, f.nmfantasia, c.parcini`).
- Colunas legadas: cada item traz `baseAmount` (`VLCONTA`), `discountAmount`
  (`VLDESC`), `additionAmount` (`VLACRESC`/`VLACRES`), `totalAmount`
  (`VLCONTA + acréscimo − desconto`, como `cdslistaCalcFields`) e
  `totalInstallments` (contagem de `IDCONTAPAI`, como `getQuantidadeParcelas`);
  o frontend exibe a descrição no formato legado `DESCR (PARCINI / total)`.
- Filtro de período: além de `dueFrom`/`dueTo`, a lista aceita
  `paymentFrom`/`paymentTo` (`DTPAG`), reproduzindo o filtro legado por
  "Data Pagamento".
- Lookups: clientes apenas ativos (`WHERE STCLIENTE = 1`, como o combo legado de
  contas a receber); plano de contas exibido como `CDCONTA - DSCONTA`
  (`cdconta - dsconta`, como o `cdsPlanoContaCalcFields` legado) e ordenado por
  `CDCONTA`; categorias e fornecedores continuam sem filtro de situação, como no
  legado.
- Mantido o bloqueio de edição/exclusão de conta consolidada
  (`409 FINANCE_ENTRY_CONSOLIDATED`), diferença proposital confirmada pelo
  usuário (o legado permitia editar consolidada sem ajustar o lançamento
  contábil); a consolidação, a desconsolidação e o parcelamento seguem as regras
  legadas (`planoconta_lanc` com `TPLANC` 1/2, saldo recalculado na árvore
  `CDCONTA LIKE`, parcelas com valor cheio e vencimentos mensais).

## Categorias financeiras (Manager, cadastros)

Implementado sem homologação com o legado. Referências:
`untlstcategFinanc.pas/.dfm`, `untcadCategFinanc.pas/.dfm` e tags da área `3800`
do `untmodprinc.pas`: `TAG:2096` incluir, `TAG:2097` excluir, `TAG:2098`
visualizar, `TAG:2099` alterar e `TAG:2100` exportar.

`categ_financ` é um cadastro **global** (não tem `IDEMPRESA`): `IDCATEG` é
`bigint` por `SELECT UUID_SHORT()` (como o `GerarUUID` legado), `NMCATEG`
`varchar(20)` e `STCATEG` `1` Ativo / `0` Inativo (padrão 1 no insert, como o
`cdscadAfterInsert`).

Leitura (exige `TAG:1011` e as claims do ator):

- `GET /api/v1/finance/categories` — paginação (`page`/`pageSize`, padrão 20,
  máximo 100), busca `search` em `NMCATEG` e filtro `status` (`0`/`1`); ordem
  `NMCATEG, IDCATEG` (o legado ordenava por `nmcateg`).
- `GET /api/v1/finance/categories/{categoryId}` — detalhe (`id`, `name`,
  `status`).

Escrita:

- `POST /api/v1/finance/categories` (`TAG:2096`) — `201 { "id": "..." }`.
- `PUT /api/v1/finance/categories/{categoryId}` (`TAG:2099`) — `200 { "id": "..." }`.
- `DELETE /api/v1/finance/categories/{categoryId}` (`TAG:2097`) — `204`; bloqueia
  com `409 FINANCIAL_CATEGORY_IN_USE` quando a categoria é referenciada em
  `contas_pagar` ou `contas_receber` (FKs `FK_CATEGFINANC_CONTASPAGAR` e
  `FK_CATEGFINANCCONTASREC`; o `PodeExcluir` legado era sempre `true` e a
  exclusão direta falharia nas FKs).

Regras: `name` obrigatório (20, gravado com `Trim`), `status` `0`/`1` (padrão 1
quando omitido). Não há checagem de nome duplicado — o legado também não validava
(`mCampoChave` era usado apenas no log de auditoria).

Diferenças propositais: `TAG:2098` (visualizar) e `TAG:2100` (exportar) sem
operação; o status é exibido como Ativo/Inativo (o legado mostrava Sim/Não na
lista e Ativo/Inativo no cadastro); exclusão bloqueada por uso (o legado não
checava).

Erros: `403 ACTOR_NOT_IDENTIFIED`, `400` de validação (`page`, `pageSize`,
`search`, `status`, `categoryId`, `name`, `value` p/ MySQL 1406),
`404 FINANCIAL_CATEGORY_NOT_FOUND`, `409 FINANCIAL_CATEGORY_IN_USE`,
`409 FINANCIAL_CATEGORY_WRITE_CONFLICT`, `400 FINANCIAL_CATEGORY_REFERENCE_MISSING`,
`503 FINANCIAL_CATEGORY_UNAVAILABLE` e `503 FINANCIAL_CATEGORY_WRITE_UNAVAILABLE`.
