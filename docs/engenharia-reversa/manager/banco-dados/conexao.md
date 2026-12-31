# Agilium Manager — conexao de banco

## Confirmacoes

- Tipo: `TSQLConnection`.
- O nome de arquivo usado por `DataModuleCreate` e `agilium_manager.ini`.
- Chaves de configuracao observadas: banco, host, usuario, senha.
- Driver MySQL foi declarado via `Data.DBXMySQL`.
- SQL Server aparece em comentarios/branches alternativos do mesmo DataModule.
- Interbase aparece em regras de emissao de IDs.

Evidencia principal: [untmodprinc.pas](../../../untmodprinc.pas):1273-1347.

## Configuracoes sensiveis

Nenhuma senha ou credencial sera registrada nesta documentacao.

PENDENTE DE INVESTIGACAO:

- SGBD efetivamente suportado pelo deploy atual.
- Driver real definido no componente DFM.
- Tabelas, views, procedures, triggers e indices.
- Transacoes e nivel de isolamento efetivo.

