param(
  [Parameter(Mandatory=$true)][long]$Version,
  [Parameter(Mandatory=$true)][string]$Zip,
  [Parameter(Mandatory=$true)][string]$ZipUrl,
  [string]$Manifest = 'manifest.txt'
)
$ErrorActionPreference = 'Stop'
if ($Version -le 7) { throw 'Use an increasing version number greater than 7' }
$uri = [Uri]$ZipUrl
if (!$uri.IsAbsoluteUri -or $uri.Scheme -ne 'https' -or $uri.UserInfo -or $ZipUrl -match '[\r\n]') { throw 'Use HTTPS without credentials' }
Add-Type -AssemblyName System.Security
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zipPath = (Resolve-Path $Zip).Path
$archive = [IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    if (!$archive.GetEntry('Multi Theft Auto.exe') -or !($archive.Entries | Where-Object { $_.FullName.Replace('\','/') -eq 'MTA/core.dll' })) { throw 'ZIP must contain the client files at its root' }
} finally { $archive.Dispose() }
$key = Join-Path $env:USERPROFILE '.amursky-signing\private-key.dpapi'
if (!(Test-Path $key)) { throw 'Private signing key not found for this Windows user' }
$raw = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($key),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
$rsa = [Security.Cryptography.RSACryptoServiceProvider]::new([Security.Cryptography.CspParameters]::new(24))
$rsa.PersistKeyInCsp = $false
try {
    $rsa.FromXmlString([Text.Encoding]::UTF8.GetString($raw))
    $sha = (Get-FileHash -Algorithm SHA256 $zipPath).Hash.ToLowerInvariant()
    $payload = [Text.Encoding]::UTF8.GetBytes("$Version`n$ZipUrl`n$sha")
    $sig = $rsa.SignData($payload,[Security.Cryptography.CryptoConfig]::MapNameToOID('SHA256'))
    $output = [Convert]::ToBase64String($payload)+"`n"+[Convert]::ToBase64String($sig)+"`n"
    [IO.File]::WriteAllText([IO.Path]::GetFullPath($Manifest),$output,[Text.Encoding]::ASCII)
    Write-Host "Signed update V$Version. Upload the ZIP, then manifest.txt." -ForegroundColor Green
} finally { $rsa.Dispose(); [Array]::Clear($raw,0,$raw.Length) }
