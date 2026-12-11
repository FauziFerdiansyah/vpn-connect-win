# Downloads the OpenVPN installers that ship inside the VPN Connect setup and checks their SHA-256 hashes.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'installer\deps'
New-Item -ItemType Directory -Force -Path $out | Out-Null
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Get-Content (Join-Path $PSScriptRoot 'openvpn-msi.txt') | Where-Object { $_ -and -not $_.StartsWith('#') } | ForEach-Object {
    $name, $hash = $_ -split '\s+'
    $file = Join-Path $out $name
    if (-not (Test-Path $file)) {
        Write-Host "Downloading $name"
        try { Invoke-WebRequest -UseBasicParsing "https://swupdate.openvpn.org/community/releases/$name" -OutFile $file }
        catch { Invoke-WebRequest -UseBasicParsing "https://build.openvpn.net/downloads/releases/$name" -OutFile $file }
    }
    $actual = (Get-FileHash -Algorithm SHA256 $file).Hash.ToLowerInvariant()
    if ($actual -ne $hash) { Remove-Item $file; throw "Hash mismatch for $name ($actual)" }
}
Write-Host "OpenVPN installers ready in $out"
