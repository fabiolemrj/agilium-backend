<#
.SYNOPSIS
    Lists the machines that answer on the local subnet (ping sweep + ARP + name lookup).

.DESCRIPTION
    Read-only discovery helper for the Agilium local network. It does not change any
    configuration. Use it to find the server (machine running MySQL + APIs) and the
    workstations (PDV/Manager) on the same LAN.

.PARAMETER Subnet
    Network prefix in CIDR form. Default: the subnet of the active IPv4 interface that
    has a default gateway. Example: 192.168.100.0/24

.PARAMETER TimeoutMs
    Ping timeout per address, in milliseconds. Default: 700.

.PARAMETER Ports
    Optional list of TCP ports probed on each machine found (default: 5179, 5154, 4200, 4201, 3306).
#>
[CmdletBinding()]
param(
    [string]$Subnet,
    [int]$TimeoutMs = 700,
    [int[]]$Ports = @(5179, 5154, 4200, 4201, 3306)
)

$ErrorActionPreference = 'Stop'

function Get-Mask([int]$prefix) {
    $value = [Math]::Pow(2, 32) - [Math]::Pow(2, (32 - $prefix))
    return [uint32]$value
}

function ConvertTo-UInt32([System.Net.IPAddress]$address) {
    return [BitConverter]::ToUInt32(($address.GetAddressBytes()[3..0]), 0)
}

function ConvertFrom-UInt32([uint32]$value) {
    return ([BitConverter]::GetBytes([uint32]$value)[3..0]) -join '.'
}

function Get-LocalSubnet {
    $config = Get-NetIPConfiguration | Where-Object {
        $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up'
    } | Select-Object -First 1
    if (-not $config) {
        throw 'Nenhuma interface IPv4 ativa com gateway padrao foi encontrada.'
    }

    $address = $config.IPv4Address[0]
    $prefix = [int]$address.PrefixLength
    $mask = Get-Mask $prefix
    $network = (ConvertTo-UInt32 $address.IPAddress) -band $mask
    return [pscustomobject]@{
        Cidr   = '{0}/{1}' -f (ConvertFrom-UInt32 $network), $prefix
        Prefix = $prefix
    }
}

function Expand-Subnet([string]$cidr) {
    $parts = $cidr.Split('/')
    if ($parts.Count -ne 2) { throw "Subnet invalido: $cidr (use 192.168.100.0/24)." }

    $address = [System.Net.IPAddress]::Parse($parts[0])
    $prefix = [int]$parts[1]
    if ($prefix -lt 24 -or $prefix -gt 30) {
        throw 'Por seguranca apenas prefixos /24 a /30 sao aceitos na descoberta.'
    }

    $mask = Get-Mask $prefix
    $network = (ConvertTo-UInt32 $address) -band $mask
    $hostMask = [uint32]([uint64]4294967295 - [uint64]$mask)
    $broadcast = [uint32]($network -bor $hostMask)
    $list = New-Object System.Collections.Generic.List[string]
    for ($n = [uint64]($network + 1); $n -lt [uint64]$broadcast; $n++) {
        $list.Add((ConvertFrom-UInt32 ([uint32]$n)))
    }

    return $list
}

function Resolve-HostName([string]$ip) {
    try {
        $entry = [System.Net.Dns]::GetHostEntry($ip)
        if ($entry.HostName -and $entry.HostName -ne $ip) { return $entry.HostName }
    } catch { }
    return ''
}

function Test-PortOpen([string]$ip, [int]$port, [int]$TimeoutMs = 300) {
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $task = $client.ConnectAsync($ip, $port)
        return ($task.Wait($TimeoutMs) -and $client.Connected)
    } catch {
        return $false
    } finally {
        $client.Close()
    }
}

if (-not $Subnet) {
    $local = Get-LocalSubnet
    $Subnet = $local.Cidr
    Write-Host "Sub-rede ativa detectada: $Subnet"
}

$hosts = Expand-Subnet $Subnet
Write-Host "Sondando $($hosts.Count) enderecos em $Subnet ..."

$probes = foreach ($ip in $hosts) {
    $ping = New-Object System.Net.NetworkInformation.Ping
    [pscustomobject]@{ Ip = $ip; Task = $ping.SendPingAsync($ip, $TimeoutMs) }
}
[System.Threading.Tasks.Task]::WhenAll([System.Threading.Tasks.Task[]]($probes | ForEach-Object { $_.Task })).Wait($TimeoutMs + 5000) | Out-Null

$alive = foreach ($probe in $probes) {
    try {
        if ($probe.Task.IsCompleted -and $probe.Task.Result.Status -eq 'Success') { $probe.Ip }
    } catch { }
}

$arp = @{}
try {
    $arpOutput = arp -a
    foreach ($line in $arpOutput) {
        if ($line -match '^\s*(\d+\.\d+\.\d+\.\d+)\s+([0-9a-fA-F-]{17})\s') {
            $arp[$matches[1]] = $matches[2].ToLowerInvariant()
        }
    }
} catch { }

$localAddresses = @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
    ForEach-Object { $_.IPAddress })

$candidates = New-Object System.Collections.Generic.List[string]
foreach ($ip in $alive) { $candidates.Add($ip) }
foreach ($ip in $arp.Keys) {
    if ($hosts -contains $ip -and -not $alive.Contains($ip)) { $candidates.Add($ip) }
}

$rows = foreach ($ip in ($candidates | Sort-Object -Unique)) {
    $isLocal = $localAddresses -contains $ip
    $open = @()
    if (-not $isLocal) {
        foreach ($port in $Ports) {
            if (Test-PortOpen -ip $ip -port $port) { $open += $port }
        }
    }

    $name = Resolve-HostName $ip
    if ($isLocal) { $name = "$env:COMPUTERNAME (esta maquina)" }

    [pscustomobject]@{
        Ip     = $ip
        Nome   = $name
        Mac    = $(if ($arp.ContainsKey($ip)) { $arp[$ip] } else { '' })
        Ping   = $(if ($alive.Contains($ip)) { 'sim' } else { 'nao (so ARP)' })
        Portas = $(if ($isLocal) { '(local)' } else { ($open -join ', ') })
    }
}

$rows | Sort-Object { [int]($_.Ip.Split('.')[3]) } | Format-Table -AutoSize
Write-Host ''
Write-Host 'Servidor Agilium: use o IP da maquina que responde nas portas 5179 (Manager API) e 5154 (PDV API).'
Write-Host 'Maquinas de caixa: acessam o frontend em http://<ip-do-servidor>:4200 (Manager) e :4201 (PDV).'
