# Compile ElgatoLink en un seul exe (compilateur C# fourni avec Windows, .NET Framework 4.x) : .\build.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out  = if ($env:EL_OUT) { $env:EL_OUT } else { Join-Path $root 'dist' }
New-Item -ItemType Directory -Force $out | Out-Null
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$args2 = @('/nologo','/target:winexe','/platform:x64','/unsafe','/optimize+','/codepage:65001',"/out:$out\ElgatoLink.exe",
  '/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.Xml.dll','/r:System.Security.dll')
$ico = Join-Path $root 'ElgatoLink.ico'
Get-ChildItem (Join-Path $root 'assets') -Filter *.png -ErrorAction SilentlyContinue | ForEach-Object { $args2 += "/resource:$($_.FullName),logo-$($_.Name)" }
if (Test-Path $ico) { $args2 += "/win32icon:$ico" }
& $csc @args2 $src
if ($LASTEXITCODE -ne 0) { throw 'Echec de la compilation' }
"OK : dist\ElgatoLink.exe"
