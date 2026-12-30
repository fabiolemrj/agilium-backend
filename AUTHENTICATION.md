# Autenticação

## Estado atual

Esta implementação valida credenciais e autorizacoes legadas em leitura no MySQL.

O validador local da licenca esta implementado, mas a emissao real de JWT permanece bloqueada até a homologação com uma conta técnica somente leitura.

A comparação temporária da senha MD5 decodifica o hexadecimal armazenado para bytes antes da comparação; letras hexadecimais maiúsculas ou minúsculas representam o mesmo hash. A senha digitada continua sensível a maiúsculas/minúsculas.

O checksum legado K6 também é comparado como bytes MD5, sem depender de maiúsculas/minúsculas na representação hexadecimal.

Em `Development`, uma falha `LICENSE_INVALID` retorna também `licenseValidationResult` com um código categórico (por exemplo, campo K ausente, divergência de CNPJ, PDVs, validade, serial ou checksum). Nenhum valor K-field, CNPJ ou dado de licença é retornado. Fora de `Development`, a resposta continua genérica.

A transformação `mtXChange` normaliza os índices por wrap-around como no Delphi, inclusive para strings longas; teste de ida e volta cobre o limite.

## Contrato compartilhado

- `LoginRequest`
- `AuthenticatedUser`
- `LoginResult`
- `IAuthenticationService`
- `LegacyAuthenticationService`
- `LegacyAuthenticationRepository` (somente leitura)

## Endpoints

### Manager

`GET http://localhost:5179/api/v1/auth/companies`

`POST http://localhost:5179/api/v1/auth/login`

### PDV

`POST http://localhost:5154/api/v1/auth/login`

## Payload

```json
{
  "application": "MANAGER",
  "userName": "<usuario autorizado>",
  "password": "<senha do usuario>",
  "companyId": 1
}
```

A lista de empresas retorna somente `companyId` e `displayName`. Os IDs são
serializados como texto para o cliente Angular preservar o valor completo de
MySQL `BIGINT` antes de enviá-lo como inteiro no JSON do login. O schema
documentado de `empresa` não possui indicador de ativo; conforme o
comportamento selecionado para o login, o endpoint lista todas as linhas
existentes em `empresa`. Esse endpoint pré-autenticação expõe os IDs e nomes
de exibição das empresas e deve ser servido somente por HTTPS em produção.

## Resposta

Retorna um resultado de autenticacao legada sem senha ou hash.

Falhas de licenca ou validacao pendente nao retornam sucesso.

O JWT so sera emitido quando:

- a chave `AGILIUM_JWT_SIGNING_KEY` estiver configurada com pelo menos 32 caracteres;
- a validacao da licenca estiver habilitada e implementada;
- o usuario estiver ativo;
- o usuario estiver autorizado pela empresa;
- o perfil tiver permissoes carregadas.

Connection strings invalidas retornam `503 DATABASE_CONNECTION_STRING_INVALID`.
Para depuracao local no Visual Studio, configure `ConnectionStrings:LegacyMySql`
e uma chave `Jwt:SigningKey` com pelo menos 32 caracteres em
`Agilium.Manager.API/appsettings.Development.json`. Esse arquivo e ignorado pelo
Git; nunca coloque credenciais no `appsettings.json` compartilhado. O perfil
`http` do projeto define `ASPNETCORE_ENVIRONMENT=Development`.

Alternativamente, use `run-manager-local.ps1`, que solicita a connection string
em prompt oculto.
