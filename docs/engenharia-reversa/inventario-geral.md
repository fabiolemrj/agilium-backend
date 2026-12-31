# Inventario geral

## Projetos principais

| Projeto | Arquivo principal | Projeto IDE | Referencias DCC | Confirmacao |
|---|---|---|---|---|
| Agilium Manager | [agilium_manager.dpr](../../agilium_manager.dpr) | [agilium_manager.dproj](../../agilium_manager.dproj) | 167 | CONFIRMADO NO CODIGO |
| Agilium PDV | [PDV/agilium_pdv.dpr](../../PDV/agilium_pdv.dpr) | [PDV/agilium_pdv.dproj](../../PDV/agilium_pdv.dproj) | 83 | CONFIRMADO NO CODIGO |

Os dois `.dproj` tem `ProjectVersion=18.1`, `FrameworkType=VCL`, `AppType=Application` e plataforma `Win32`.

## Tecnologias confirmadas

- Delphi VCL, Windows.
- DBExpress com `TSQLConnection`.
- Data.DBXMySQL declarado nos dois DataModules.
- DbxMsSQL mencionado como importacao alternativa comentada/condicional.
- Indy para SMTP/HTTP/SSL.
- FastReport para relatorios e exportacao PDF.
- Excel Automation.
- JVCL/JvAppStorage/JvPropertyStore/JvTranslateString em `C:\DelphiComponents\JVCL`.
- ACBR nas paths de unit search do Manager.
- WinSock/Windows API usados na inicializacao.

Evidencias:
- [agilium_manager.dpr](../../agilium_manager.dpr):1-19
- [agilium_manager.dproj](../../agilium_manager.dproj):1-34
- [untmodprinc.pas](../../untmodprinc.pas):1-29
- [PDV/agilium_pdv.dproj](../../PDV/agilium_pdv.dproj):1-34
- [PDV/untmodprinc.pas](../../PDV/untmodprinc.pas):1-29

## Estrutura de diretorios relevantes

| Area | Evidencia | Uso inicial |
|---|---|---|
| `Servicos/` | Units `untServico*.pas` | Regras de acesso a dados e operacoes por dominio |
| `Classes/` | Models de venda, licenca e respostas | DTO/modelos em memoria |
| `Tabelas Auxiliares/` | NCM, CEST, CFOP | Dados auxiliares fiscais |
| `bkpbd/script/` | Arquivos `.txt` por tabela | PENDENTE: conferir se sao dumps ou scripts |
| `PDV/` | DPR, DPROJ, telas e DataModule proprios | Frente de loja |
| `webServices/` | Projeto wsAgilium e pacotes | Integracao HTTP/WebServices |
| `Site Mercado/` | Projeto separado e SQL | Integracao de pedidos/produtos |

## Limites do inventario inicial

- Nao foi confirmado o schema completo do banco.
- Nao foram contabilizados automaticamente DLL/BPL externas por fora das referencias DPROJ.
- Nao foi feita execucao ou instrumentacao do sistema.
- As credenciais de INI nao foram registradas nem consultadas.
