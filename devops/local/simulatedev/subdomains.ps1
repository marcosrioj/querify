param([Parameter(Mandatory)][ValidateSet("up", "down")][string]$Action)

$ErrorActionPreference = "Stop"
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "Run this script as Administrator to edit the hosts file."
}

$hostsFile = Join-Path $env:SystemRoot "System32\drivers\etc\hosts"
$begin = "# >>> QUERIFY LOCAL SUBDOMAINS >>>"
$end = "# <<< QUERIFY LOCAL SUBDOMAINS <<<"
$original = [System.IO.File]::ReadAllLines($hostsFile)
$lines = [System.Collections.Generic.List[string]]::new()
$inside = $false
$seen = $false
foreach ($line in $original) {
    if ($line -eq $begin) {
        if ($inside -or $seen) { throw "Duplicate Querify hosts marker." }
        $inside = $true
        $seen = $true
    } elseif ($line -eq $end) {
        if (-not $inside) { throw "Unmatched Querify hosts marker." }
        $inside = $false
    } elseif (-not $inside) {
        $lines.Add($line)
    }
}
if ($inside) { throw "Unclosed Querify hosts marker." }

$compose = Join-Path $PSScriptRoot "compose.yml"
if ($Action -eq "up") {
    $hostsList = [System.IO.File]::ReadAllLines((Join-Path $PSScriptRoot "hosts"))
    $lines.Add($begin)
    $lines.AddRange($hostsList)
    $lines.Add($end)
    $certDir = Join-Path $PSScriptRoot "runtime\certs"
    New-Item -ItemType Directory -Path $certDir -Force | Out-Null
    $cert = Join-Path $certDir "local.crt"
    $key = Join-Path $certDir "local.key"
    if (-not (Test-Path $cert) -and -not (Test-Path $key)) {
        $names = ($hostsList | ForEach-Object { "DNS:" + ($_ -split "\s+")[1] }) -join ","
        openssl req -x509 -newkey rsa:2048 -nodes -days 365 `
            -subj "/CN=dev.portal.querify.net" -addext "subjectAltName=$names" `
            -keyout $key -out $cert
        if ($LASTEXITCODE -ne 0) { throw "Could not generate the local certificate." }
    } elseif (-not ((Test-Path $cert -PathType Leaf) -and (Test-Path $key -PathType Leaf))) {
        throw "Provide both local.crt and local.key or move the incomplete pair out of runtime/certs."
    }
    docker compose -f $compose up -d --force-recreate --wait
} else {
    docker compose -f $compose down
}
if ($LASTEXITCODE -ne 0) { throw "Docker Compose failed." }

if (($lines -join "`n") -cne ($original -join "`n")) {
    $backupDir = Join-Path $PSScriptRoot "runtime\hosts-backups"
    New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
    Copy-Item -Path $hostsFile -Destination "$backupDir\hosts.$(Get-Date -Format yyyyMMdd-HHmmss-fff).bak"
    [System.IO.File]::WriteAllLines($hostsFile, $lines)
}
