param([string]$Output = 'InstallFiles')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root $Output
if (!(Test-Path $out)) { New-Item -ItemType Directory -Path $out | Out-Null }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { throw 'Windows .NET Framework C# compiler not found' }
$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Security.dll')
$compilerArgs = @('/nologo','/target:winexe','/platform:x86','/optimize+','/codepage:65001',('/out:'+(Join-Path $out 'AMURSKY ONLINE.exe')),('/win32icon:'+(Join-Path $root 'Client/launch/resource/mtaicon.ico')),('/resource:'+(Join-Path $PSScriptRoot 'public-key.xml')+',Amursky.PublicKey'))
foreach ($r in $refs) { $compilerArgs += '/reference:'+$r }
$compilerArgs += Join-Path $PSScriptRoot 'Launcher.cs'
& $csc @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Launcher compilation failed' }
