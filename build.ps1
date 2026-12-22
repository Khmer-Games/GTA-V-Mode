# Builds KhmerVoice.dll and (optionally) installs it into GTA V\scripts.
#   .\build.ps1                      build only  -> dist\
#   .\build.ps1 -Install             build + copy into the GTA V scripts folder
#   .\build.ps1 -GtaDir "E:\Games\GTAV" -Install
param(
    [string]$GtaDir = "C:\Program Files (x86)\Steam\steamapps\common\Grand Theft Auto V",
    [switch]$Install
)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path

# --- find the C# compiler (Roslyn from Visual Studio / Build Tools) ---
$csc = $null
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (Test-Path $vswhere) {
    $vs = & $vswhere -latest -products * -property installationPath
    if ($vs) { $c = Join-Path $vs "MSBuild\Current\Bin\Roslyn\csc.exe"; if (Test-Path $c) { $csc = $c } }
}
if (-not $csc) {
    $csc = Get-ChildItem "${env:ProgramFiles(x86)}\Microsoft Visual Studio", "$env:ProgramFiles\Microsoft Visual Studio" -Recurse -Filter csc.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match 'Roslyn' } | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $csc) { throw "C# compiler not found. Install 'Visual Studio Build Tools' with the .NET desktop build tools workload." }

# --- find ScriptHookVDotNet3.dll ---
$shvdn = @(
    (Join-Path $here "lib\ScriptHookVDotNet3.dll"),
    (Join-Path $GtaDir "ScriptHookVDotNet3.dll")
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $shvdn) {
    throw "ScriptHookVDotNet3.dll not found. Install ScriptHookVDotNet into '$GtaDir' (or copy the DLL to $here\lib) first."
}

$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = Join-Path $here "dist"
New-Item -ItemType Directory -Force $out | Out-Null

& $csc /nologo /target:library /platform:x64 /optimize+ /langversion:latest `
    "/out:$out\KhmerVoice.dll" `
    "/reference:$shvdn" `
    "/reference:$fw\System.Windows.Forms.dll" `
    "/reference:$fw\System.Drawing.dll" `
    "/reference:$fw\System.Core.dll" `
    (Get-ChildItem (Join-Path $here "src") -Filter *.cs | ForEach-Object FullName)
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
Write-Host "Built $out\KhmerVoice.dll" -ForegroundColor Green

if ($Install) {
    $scripts = Join-Path $GtaDir "scripts"
    New-Item -ItemType Directory -Force $scripts | Out-Null
    Copy-Item "$out\KhmerVoice.dll" $scripts -Force
    if (-not (Test-Path (Join-Path $scripts "KhmerVoice.ini"))) { Copy-Item (Join-Path $here "KhmerVoice.ini") $scripts }
    Copy-Item (Join-Path $here "KhmerVoice") $scripts -Recurse -Force
    Write-Host "Installed into $scripts" -ForegroundColor Green
}
