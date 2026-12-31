<#
.SYNOPSIS
    Encerra tuneis de desenvolvimento abertos por iniciar-tunel.ps1.

.DESCRIPTION
    Le os arquivos de estado em .runtime\tunnel-*.json, encerra o cloudflared
    correspondente e remove o estado.

.PARAMETER Servico
    Encerra apenas o tunel deste servico (manager-api, pdv-api, manager-web, pdv-web).
    Sem o parametro, encerra todos.

.EXAMPLE
    .\parar-tunel.ps1
    .\parar-tunel.ps1 -Servico manager-api
#>
[CmdletBinding()]
param(
    [string]$Servico = ''
)

$ErrorActionPreference = 'Stop'

$runtimeDir = Join-Path $PSScriptRoot '.runtime'
$arquivos = @(Get-ChildItem -LiteralPath $runtimeDir -Filter 'tunnel-*.json' -ErrorAction SilentlyContinue)

if ($arquivos.Count -eq 0) {
    Write-Host 'Nenhum tunel em execucao.'
    return
}

$encontrou = $false
foreach ($arquivo in $arquivos) {
    try {
        $estado = Get-Content -LiteralPath $arquivo.FullName -Raw | ConvertFrom-Json
    }
    catch {
        Remove-Item -LiteralPath $arquivo.FullName -Force -ErrorAction SilentlyContinue
        continue
    }

    if ($Servico -and ($estado.servico -ne $Servico)) {
        continue
    }

    $encontrou = $true
    $processo = Get-Process -Id $estado.pid -ErrorAction SilentlyContinue
    if ($processo) {
        Stop-Process -Id $estado.pid -Force
        Write-Host "Tunel encerrado: $($estado.servico) (PID $($estado.pid)) $($estado.url)"
    }
    else {
        Write-Host "Tunel ja nao estava ativo: $($estado.servico) (PID $($estado.pid))"
    }

    Remove-Item -LiteralPath $arquivo.FullName -Force -ErrorAction SilentlyContinue
}

if (-not $encontrou) {
    Write-Host "Nenhum tunel em execucao para o servico '$Servico'."
}
