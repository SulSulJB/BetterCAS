# Compiles BetterCAS.dll on Windows without Visual Studio, with the Roslyn compiler of the
# .NET SDK, against the .NET Framework 2.0 mscorlib/System that every Windows ships in
# C:\Windows\Microsoft.NET\Framework\v2.0.50727 (same references as the Visual Studio build:
# mscorlib 2.0.0.0, runtime v2.0.50727).
#   powershell -File tools\build_win.ps1 [output.dll]
# Needs the game's DLLs and MonoPatcher.dll in src\References (never committed).
param([string]$Out = "")
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '..\src' | Resolve-Path
if (-not $Out) { $Out = Join-Path $src 'bin\BetterCAS.dll' }
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
$csc = Get-ChildItem 'C:\Program Files\dotnet\sdk\*\Roslyn\bincore\csc.dll' | Sort-Object FullName | Select-Object -Last 1
if (-not $csc) { throw 'No .NET SDK Roslyn compiler found under C:\Program Files\dotnet\sdk' }
$fx = 'C:\Windows\Microsoft.NET\Framework\v2.0.50727'
$files = @(Get-ChildItem $src -Filter *.cs | ForEach-Object { $_.FullName }) + @(Get-ChildItem (Join-Path $src 'Properties') -Filter *.cs | ForEach-Object { $_.FullName })
$refs = @("-r:$fx\mscorlib.dll", "-r:$fx\System.dll", "-r:$fx\System.Xml.dll") + @(Get-ChildItem (Join-Path $src 'References') -Filter *.dll | ForEach-Object { "-r:$($_.FullName)" })
$rsp = Join-Path $env:TEMP 'bettercas_build.rsp'
$lines = @('-nologo', '-nostdlib+', '-target:library', '-optimize+', '-debug-', '-langversion:7.3', '-deterministic',
  '-nowarn:0169,0414,0649,0219,0168', "-out:`"$Out`"") + ($refs | ForEach-Object { "`"$_`"" }) + ($files | ForEach-Object { "`"$_`"" })
[IO.File]::WriteAllLines($rsp, $lines)
& dotnet $csc.FullName -noconfig "@$rsp"
if ($LASTEXITCODE -ne 0) { throw "compile failed ($LASTEXITCODE)" }
Write-Host "built $Out"
