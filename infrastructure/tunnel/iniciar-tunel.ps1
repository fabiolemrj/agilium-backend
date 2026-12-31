<#
.SYNOPSIS
    Abre um tunel de desenvolvimento (Cloudflare Quick Tunnel) para um servico do Agilium.

.DESCRIPTION
    Publica um servico local (API ou web) em uma URL HTTPS temporaria
    https://<aleatorio>.trycloudflare.com, acessivel pela internet sem abrir portas
    no roteador e sem criar conta na Cloudflare.

    O tunel e somente para desenvolvimento/homologacao: encerre com Ctrl+C ou com
    .\parar-tunel.ps1 quando terminar.

    O binario cloudflared.exe e procurado nesta ordem:
      - parametro -Cloudflared
      - variavel de ambiente AGILIUM_CLOUDFLARED
      - PATH (comando cloudflared)
      - %LOCALAPPDATA%\Agilium\tools\cloudflared.exe
      - se nao existir, e baixado do release oficial no GitHub (use -NaoBaixar para impedir)

.PARAMETER Servico
    Servico a publicar: manager-api (5179), pdv-api (5154), manager-web (4200),
    pdv-web (4201) ou custom (exige -Porta).

.PARAMETER Porta
    Porta local a publicar. Sobrescreve a porta padrao do servico.

.PARAMETER Cloudflared
    Caminho explicito do cloudflared.exe.

.PARAMETER NaoBaixar
    Nao baixa o cloudflared.exe se nao estiver instalado.

.PARAMETER TimeoutSegundos
    Tempo maximo de espera pela URL publica (padrao 40).

.EXAMPLE
    .\iniciar-tunel.ps1
    Publica a Agilium Manager API (http://localhost:5179).

.EXAMPLE
    .\iniciar-tunel.ps1 -Servico manager-web
    Publica o Angular dev server do Manager (http://localhost:4200).
#>
[CmdletBinding()]
param(
    [ValidateSet('manager-api', 'pdv-api', 'manager-web', 'pdv-web', 'custom')]
    [string]$Servico = 'manager-api',

    [int]$Porta = 0,

    [string]$Cloudflared = '',

    [switch]$NaoBaixar,

    [int]$TimeoutSegundos = 40
)

$ErrorActionPreference = 'Stop'

$portasPorServico = @{
    'manager-api' = 5179
    'pdv-api'     = 5154
    'manager-web' = 4200
    'pdv-web'     = 4201
}

if ($Porta -le 0) {
    if ($Servico -eq 'custom') {
        throw 'Informe -Porta ao usar -Servico custom.'
    }
    $Porta = $portasPorServico[$Servico]
}

function Resolve-Cloudflared {
    param(
        [string]$CaminhoInformado,
        [switch]$SemDownload
    )

    if ($CaminhoInformado) {
        if (-not (Test-Path -LiteralPath $CaminhoInformado)) {
            throw "cloudflared nao encontrado em '$CaminhoInformado'."
        }
        return (Resolve-Path -LiteralPath $CaminhoInformado).Path
    }

    if ($env:AGILIUM_CLOUDFLARED -and (Test-Path -LiteralPath $env:AGILIUM_CLOUDFLARED)) {
        return $env:AGILIUM_CLOUDFLARED
    }

    $comando = Get-Command cloudflared -ErrorAction SilentlyContinue
    if ($comando) {
        return $comando.Source
    }

    $destino = Join-Path $env:LOCALAPPDATA 'Agilium\tools\cloudflared.exe'
    if (Test-Path -LiteralPath $destino) {
        return $destino
    }

    if ($SemDownload) {
        throw 'cloudflared nao encontrado. Instale-o (winget install Cloudflare.cloudflared) ou execute sem -NaoBaixar.'
    }

    Write-Host 'cloudflared nao encontrado; baixando binario portatil do GitHub...'
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destino) | Out-Null
    $origem = 'https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-windows-amd64.exe'
    $progressoAnterior = $ProgressPreference
    $ProgressPreference = 'SilentlyContinue'
    try {
        Invoke-WebRequest -Uri $origem -OutFile $destino -UseBasicParsing -TimeoutSec 300
    }
    finally {
        $ProgressPreference = $progressoAnterior
    }

    if (-not (Test-Path -LiteralPath $destino)) {
        throw 'Falha ao baixar o cloudflared.'
    }

    return $destino
}

$runtimeDir = Join-Path $PSScriptRoot '.runtime'
New-Item -ItemType Directory -Force -Path $runtimeDir | Out-Null

$exe = Resolve-Cloudflared -CaminhoInformado $Cloudflared -SemDownload:$NaoBaixar

$escuta = Get-NetTCPConnection -State Listen -LocalPort $Porta -ErrorAction SilentlyContinue
if (-not $escuta) {
    Write-Warning "Nenhum processo escutando na porta $Porta. Inicie o servico antes (ex.: dotnet run --launch-profile lan) para a URL publica responder."
}

$logFile = Join-Path $runtimeDir "cloudflared-$Servico.log"
$stdoutFile = Join-Path $runtimeDir "cloudflared-$Servico.stdout.log"
$stderrFile = Join-Path $runtimeDir "cloudflared-$Servico.stderr.log"
$estadoPath = Join-Path $runtimeDir "tunnel-$Servico.json"

foreach ($arquivo in @($logFile, $stdoutFile, $stderrFile)) {
    if (Test-Path -LiteralPath $arquivo) {
        Remove-Item -LiteralPath $arquivo -Force -ErrorAction SilentlyContinue
    }
}

$argumentos = @(
    'tunnel',
    '--url', "http://localhost:$Porta",
    '--no-autoupdate',
    '--logfile', $logFile
)

$processo = $null
$urlPublica = $null
$padraoUrl = 'https://[a-z0-9-]+\.trycloudflare\.com'

try {
    Write-Host "Abrindo tunel Cloudflare para http://localhost:$Porta ..."
    $processo = Start-Process -FilePath $exe `
        -ArgumentList $argumentos `
        -PassThru `
        -WindowStyle Hidden `
        -RedirectStandardOutput $stdoutFile `
        -RedirectStandardError $stderrFile

    $limite = (Get-Date).AddSeconds($TimeoutSegundos)
    while ((Get-Date) -lt $limite) {
        $processo.Refresh()
        if ($processo.HasExited) {
            break
        }

        foreach ($arquivo in @($logFile, $stderrFile, $stdoutFile)) {
            if (-not (Test-Path -LiteralPath $arquivo)) {
                continue
            }
            $conteudo = Get-Content -LiteralPath $arquivo -Raw -ErrorAction SilentlyContinue
            if ($conteudo -and ($conteudo -match $padraoUrl)) {
                $urlPublica = $Matches[0]
                break
            }
        }

        if ($urlPublica) {
            break
        }

        Start-Sleep -Milliseconds 500
    }

    if (-not $urlPublica) {
        $detalhe = ''
        foreach ($arquivo in @($logFile, $stderrFile, $stdoutFile)) {
            if (Test-Path -LiteralPath $arquivo) {
                $detalhe += (Get-Content -LiteralPath $arquivo -Tail 15 -ErrorAction SilentlyContinue) -join "`n"
            }
        }
        throw "Nao foi possivel obter a URL publica do tunel em $TimeoutSegundos s. Ultimas linhas do log:`n$detalhe"
    }

    $estado = [pscustomobject]@{
        servico    = $Servico
        porta      = $Porta
        localUrl   = "http://localhost:$Porta"
        url        = $urlPublica
        pid        = $processo.Id
        iniciadoEm = (Get-Date).ToString('o')
        log        = $logFile
    }
    $estado | ConvertTo-Json | Set-Content -LiteralPath $estadoPath -Encoding UTF8

    Write-Host ''
    Write-Host 'Tunel de desenvolvimento ativo'
    Write-Host "  Servico local : $($estado.localUrl) ($Servico)"
    Write-Host "  URL publica   : $($estado.url)"
    Write-Host "  PID           : $($estado.pid)"
    Write-Host "  Log           : $logFile"
    Write-Host ''
    Write-Host 'Exemplos:'
    Write-Host "  curl.exe $($estado.url)/api/v1/info"
    Write-Host "  curl.exe -H `"Authorization: Bearer <token>`" $($estado.url)/api/v1/..."
    Write-Host ''
    Write-Host "Encerre com Ctrl+C ou execute .\parar-tunel.ps1 -Servico $Servico em outra janela."

    Wait-Process -Id $processo.Id -ErrorAction SilentlyContinue
}
finally {
    if ($processo) {
        $processo.Refresh()
        if (-not $processo.HasExited) {
            Stop-Process -Id $processo.Id -Force -ErrorAction SilentlyContinue
        }
    }

    if (Test-Path -LiteralPath $estadoPath) {
        $pidNosso = $null
        if ($processo) {
            $pidNosso = $processo.Id
        }
        try {
            $atual = Get-Content -LiteralPath $estadoPath -Raw -ErrorAction SilentlyContinue | ConvertFrom-Json
            if (($null -eq $pidNosso) -or ($atual.pid -eq $pidNosso)) {
                Remove-Item -LiteralPath $estadoPath -Force -ErrorAction SilentlyContinue
            }
        }
        catch {
            Remove-Item -LiteralPath $estadoPath -Force -ErrorAction SilentlyContinue
        }
    }

    Write-Host 'Tunel encerrado.'
}
