# Builds KhmerVoiceManager.exe (Windows app) with the C# compiler from Visual Studio Build Tools.
#   .\manager\build_manager.ps1                  -> D:\GameMode\KhmerVoiceManager.exe (developer copy)
#   .\manager\build_manager.ps1 -Out <file.exe>  -> somewhere else (used by make_share_zip.ps1)
param([string]$Out)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
if (-not $Out) { $Out = Join-Path $root "KhmerVoiceManager.exe" }

$csc = $null
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (Test-Path $vswhere) {
    $vs = & $vswhere -latest -products * -property installationPath
    if ($vs) { $c = Join-Path $vs "MSBuild\Current\Bin\Roslyn\csc.exe"; if (Test-Path $c) { $csc = $c } }
}
if (-not $csc) { throw "C# compiler not found (install Visual Studio Build Tools)." }

$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
# If the app is open, Windows locks the exe: build next to it instead.
if (Test-Path $Out) {
    try { $fs = [IO.File]::Open($Out, 'Open', 'ReadWrite', 'None'); $fs.Close() }
    catch { $Out = [IO.Path]::ChangeExtension($Out, ".new.exe"); Write-Warning "The app is open - building $Out instead (close the app, then rename it)." }
}
New-Item -ItemType Directory -Force (Split-Path -Parent $Out) | Out-Null
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /langversion:latest "/out:$Out" `
    "/reference:$fw\System.dll" "/reference:$fw\System.Core.dll" "/reference:$fw\System.Drawing.dll" `
    "/reference:$fw\System.Windows.Forms.dll" "/reference:$fw\System.IO.Compression.dll" `
    "/reference:$fw\System.IO.Compression.FileSystem.dll" "/reference:$fw\System.Web.Extensions.dll" `
    "/resource:$(Join-Path $here 'lang\km.tsv'),KhmerVoiceManager.km.tsv" `
    (Get-ChildItem $here -Filter *.cs | ForEach-Object FullName)
if ($LASTEXITCODE -ne 0) { throw "Manager build failed." }
Write-Host "Built $Out" -ForegroundColor Green
