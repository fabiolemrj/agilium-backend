<#
.SYNOPSIS
    Lista os tuneis de desenvolvimento ativos e, opcionalmente, testa a URL publica.

.DESCRIPTION
    Le os arquivos de estado em .runtime\tunnel-*.json e confirma se o processo do
    cloudflared continua ativo. Com -Testar, faz uma chamada HTTP pela URL publica.

.PARAMETER Testar
    Faz uma chamada HTTP pela URL publica (GET) e mostra o status obtido.

.EXAMPLE
    .\tunel-status.ps1
    .\tunel-status.ps1 -Testar
#>
[CmdletBinding()]
param(
    [switch]$Testar
)

$ErrorActionPreference = 'Stop'

$runtimeDir = Join-Path $PSScriptRoot '.runtime'
$arquivos = @(Get-ChildItem -LiteralPath $runtimeDir -Filter 'tunnel-*.json' -ErrorAction SilentlyContinue)

if ($arquivos.Count -eq 0) {
    Write-Host 'Nenhum tunel em execucao.'
    return
}

$linhas = foreach ($arquivo in $arquivos) {
    $estado = $null
    try {
        $estado = Get-Content -LiteralPath $arquivo.FullName -Raw | ConvertFrom-Json
    }
    catch {
        continue
    }

    $processo = Get-Process -Id $estado.pid -ErrorAction SilentlyContinue
    $ativo = [bool]$processo
    $http = '-'

    if ($Testar -and $ativo) {
        $caminho = '/'
        if ($estado.servico -eq 'manager-api' -or $estado.servico -eq 'pdv-api') {
            $caminho = '/api/v1/info'
        }
        try {
            $resposta = Invoke-WebRequest -Uri ($estado.url + $caminho) -UseBasicParsing -TimeoutSec 20
            $http = [string]$resposta.StatusCode
        }
        catch {
            $resposta = $_.Exception.Response
            if ($resposta) {
                $http = [string][int]$resposta.StatusCode
            }
            else {
                $http = 'ERRO'
            }
        }
    }

    [pscustomobject]@{
        Servico    = $estado.servico
        Porta      = $estado.porta
        Ativo      = $ativo
        URL        = $estado.url
        PID        = $estado.pid
        IniciadoEm = $estado.iniciadoEm
        HTTP       = $http
    }
}

$linhas | Format-Table -AutoSize
