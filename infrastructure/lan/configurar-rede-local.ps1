<#
.SYNOPSIS
    Prepares this Windows machine to share the Agilium resources with the local network.

.DESCRIPTION
    Run this script as Administrator. It does two things:
      1. Marks the active network connection as Private (Home/Work), so Windows File and
         other sharing rules apply instead of the restrictive Public profile.
      2. Creates inbound firewall rules (TCP) for the Agilium ports, scoped to the local
         subnet only (RemoteAddress LocalSubnet).

    Ports used by the platform:
      5179  Agilium Manager API   (profile "lan", http://0.0.0.0:5179)
      5154  Agilium PDV API       (profile "lan", http://0.0.0.0:5154)
      4200  Manager web (Angular dev server, 0.0.0.0)
      4201  PDV web (Angular dev server, 0.0.0.0)
      3306  MySQL (shared legacy database; keep restricted to the LAN)

.PARAMETER Ports
    TCP ports to publish. Default: 5179, 5154, 4200, 4201, 3306.

.PARAMETER Remove
    Removes the firewall rules created by this script instead of creating them.

.EXAMPLE
    .\configurar-rede-local.ps1
    .\configurar-rede-local.ps1 -Remove
#>
[CmdletBinding()]
param(
    [int[]]$Ports = @(5179, 5154, 4200, 4201, 3306),
    [switch]$Remove
)

$ErrorActionPreference = 'Stop'

$identity = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Execute este script em um PowerShell como Administrador.'
}

$rulePrefix = 'Agilium-LAN-TCP-'

if ($Remove) {
    $rules = Get-NetFirewallRule -DisplayName "$rulePrefix*" -ErrorAction SilentlyContinue
    if ($rules) {
        $rules | Remove-NetFirewallRule
        Write-Host "Regras removidas: $($rules.Count)"
    } else {
        Write-Host 'Nenhuma regra Agilium-LAN para remover.'
    }

    return
}

$profiles = Get-NetConnectionProfile
foreach ($profile in $profiles) {
    if ($profile.NetworkCategory -ne 'Private') {
        Set-NetConnectionProfile -InterfaceIndex $profile.InterfaceIndex -NetworkCategory Private
        Write-Host "Conexao '$($profile.Name)' ($($profile.InterfaceAlias)) definida como Privada."
    } else {
        Write-Host "Conexao '$($profile.Name)' ($($profile.InterfaceAlias)) ja esta como Privada."
    }
}

foreach ($port in $Ports) {
    $name = "$rulePrefix$port"
    $existing = Get-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue
    if ($existing) {
        $existing | Remove-NetFirewallRule
    }

    New-NetFirewallRule -DisplayName $name `
        -Direction Inbound `
        -Action Allow `
        -Protocol TCP `
        -LocalPort $port `
        -RemoteAddress LocalSubnet `
        -Profile Private `
        -Description "Agilium: acesso local (somente rede interna) na porta TCP $port." | Out-Null
    Write-Host "Regra criada: $name (TCP $port, rede local)"
}

Write-Host ''
Write-Host 'Resumo das regras:'
Get-NetFirewallRule -DisplayName "$rulePrefix*" |
    ForEach-Object {
        $portFilter = $_ | Get-NetFirewallPortFilter
        [pscustomobject]@{
            Regra  = $_.DisplayName
            Porta  = $portFilter.LocalPort
            Acao   = $_.Action
            Perfil = $_.Profile
            Ativa  = $_.Enabled
        }
    } | Format-Table -AutoSize

Write-Host 'Endereco IP desta maquina:'
Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } | ForEach-Object {
    "$($_.InterfaceAlias): $($_.IPv4Address[0].IPAddress)/$($_.IPv4Address[0].PrefixLength)"
}
