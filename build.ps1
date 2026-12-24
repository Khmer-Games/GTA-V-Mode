# Builds KhmerVoice.dll and (optionally) installs it into GTA V\scripts.
#   .\build.ps1                      build only  -> dist\
#   .\build.ps1 -Install             build + install into GTA V Legacy
#   .\build.ps1 -Enhanced -Install   build + install into GTA V Enhanced
#   .\build.ps1 -GtaDir "E:\Games\GTAV" -Install
param(
    [string]$GtaDir,
    [switch]$Enhanced,
    [switch]$Install
)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$steamCommon = "C:\Program Files (x86)\Steam\steamapps\common"
$legacyDir = Join-Path $steamCommon "Grand Theft Auto V"
if (-not $GtaDir) { $GtaDir = if ($Enhanced) { Join-Path $steamCommon "Grand Theft Auto V Enhanced" } else { $legacyDir } }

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

# --- find ScriptHookVDotNet3.dll to compile against ---
# Build against the official v3.6.0 API: that DLL loads on official SHVDN (Legacy) AND on
# ScriptHookVDotNet Enhanced (which maps any v3 script onto its newer v3 API).
# A DLL built against Enhanced's 3.9 API would no longer load on official 3.6.0.
$candidates = @((Join-Path $here "lib\ScriptHookVDotNet3.dll"), (Join-Path $legacyDir "ScriptHookVDotNet3.dll"))
if (Test-Path $GtaDir) { $candidates += Join-Path $GtaDir "ScriptHookVDotNet3.dll" }   # Join-Path fails on a missing drive
$shvdn = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $shvdn) {
    throw "ScriptHookVDotNet3.dll not found. Copy the official v3.6.0 ScriptHookVDotNet3.dll into $here\lib first."
}
$refVer = (Get-Item $shvdn).VersionInfo.FileVersion
Write-Host "Compiling against $shvdn ($refVer)"
if ($refVer -notlike "3.6.*") {
    Write-Warning "Reference is not ScriptHookVDotNet3 3.6.x. The built DLL may not load on official ScriptHookVDotNet (Legacy)."
}

$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = Join-Path $here "dist"
New-Item -ItemType Directory -Force $out | Out-Null

& $csc /nologo /deterministic /target:library /platform:x64 /optimize+ /langversion:latest `
    "/out:$out\KhmerVoice.dll" `
    "/reference:$shvdn" `
    "/reference:$fw\System.Windows.Forms.dll" `
    "/reference:$fw\System.Drawing.dll" `
    "/reference:$fw\System.Core.dll" `
    (Get-ChildItem (Join-Path $here "src") -Filter *.cs | ForEach-Object FullName)
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
Write-Host "Built $out\KhmerVoice.dll" -ForegroundColor Green

if ($Install) {
    if (-not (Test-Path $GtaDir)) { throw "GTA V folder not found: $GtaDir" }
    if (Get-Process GTA5, GTA5_Enhanced, GTA5_Enhanced_BE, PlayGTAV -ErrorAction SilentlyContinue) {
        throw "Close GTA V first (the game keeps files in its folder open)."
    }

    # --- check the script loaders for this edition ---
    $isEnhanced = Test-Path (Join-Path $GtaDir "GTA5_Enhanced.exe")
    $asi = Join-Path $GtaDir "ScriptHookVDotNet.asi"
    $missing = @()
    if (-not (Test-Path (Join-Path $GtaDir "ScriptHookV.dll"))) { $missing += "ScriptHookV.dll" }
    if ($isEnhanced) {
        Write-Host "Edition: GTA V Enhanced"
        if (-not (Test-Path $asi) -or (Get-Item $asi).VersionInfo.ProductName -notlike "*Enhanced*") {
            throw "GTA V Enhanced needs ScriptHookVDotNet Enhanced (SHVDNE), not official ScriptHookVDotNet. Install SHVDNE into '$GtaDir' first."
        }
        if (-not (Test-Path (Join-Path $GtaDir "xinput1_4.dll"))) { $missing += "xinput1_4.dll (Script Hook V's loader for Enhanced)" }
        if (Test-Path (Join-Path $GtaDir "dinput8.dll")) {
            Write-Warning "dinput8.dll is in the Enhanced folder. It's Script Hook V's Legacy loader and Enhanced doesn't use it; you can remove it."
        }
    } else {
        Write-Host "Edition: GTA V Legacy"
        if (-not (Test-Path $asi)) { $missing += "ScriptHookVDotNet.asi" }
        if (-not (Test-Path (Join-Path $GtaDir "dinput8.dll"))) { $missing += "dinput8.dll (Script Hook V's loader for Legacy)" }
    }

    $scripts = Join-Path $GtaDir "scripts"
    New-Item -ItemType Directory -Force $scripts | Out-Null
    Copy-Item "$out\KhmerVoice.dll" $scripts -Force
    $srcIni = Join-Path $here "KhmerVoice.ini"; $dstIni = Join-Path $scripts "KhmerVoice.ini"
    if (-not (Test-Path $dstIni)) { Copy-Item $srcIni $scripts }
    else {
        # Keep the user's settings, but add any [Section] or Key= the installed ini doesn't have yet
        # (with the comment lines just above it).
        $dst = [System.Collections.Generic.List[string]](Get-Content $dstIni)
        $section = $null; $comments = @()
        foreach ($line in Get-Content $srcIni) {
            if ($line -match '^\s*\[(.+?)\]\s*$') { $section = $Matches[1]; $comments = @(); continue }
            if ($line -match '^\s*;' -or $line -match '^\s*$') { if ($line -match '^\s*;') { $comments += $line }; continue }
            if ($line -notmatch '^\s*([^=]+?)\s*=' -or -not $section) { $comments = @(); continue }
            $key = $Matches[1]
            # find the section in the installed ini
            $start = -1
            for ($i = 0; $i -lt $dst.Count; $i++) { if ($dst[$i] -match ('^\s*\[' + [regex]::Escape($section) + '\]\s*$')) { $start = $i; break } }
            if ($start -lt 0) {
                $dst.Add(""); $dst.Add("[$section]"); $start = $dst.Count - 1
                Write-Host "Added [$section] to the installed KhmerVoice.ini"
            }
            $end = $dst.Count
            for ($i = $start + 1; $i -lt $dst.Count; $i++) { if ($dst[$i] -match '^\s*\[') { $end = $i; break } }
            $exists = $false
            for ($i = $start + 1; $i -lt $end; $i++) { if ($dst[$i] -match ('^\s*' + [regex]::Escape($key) + '\s*=')) { $exists = $true; break } }
            if (-not $exists) {
                $insertAt = $end
                while ($insertAt -gt $start + 1 -and $dst[$insertAt - 1] -match '^\s*$') { $insertAt-- }
                $new = @($comments) + $line
                $dst.InsertRange($insertAt, [string[]]$new)
                Write-Host "Added $key to [$section] in the installed KhmerVoice.ini"
            }
            $comments = @()
        }
        Set-Content -Path $dstIni -Value $dst -Encoding UTF8
    }
    # Copy the phrase list, then only voices that have every core line (greet/chat/fear/angry/pain/thanks).
    # A voice still being made (e.g. voice cloning paused half way) is left out instead of playing silent lines.
    $srcMod = Join-Path $here "KhmerVoice"; $dstMod = Join-Path $scripts "KhmerVoice"
    New-Item -ItemType Directory -Force (Join-Path $dstMod "voices") | Out-Null
    $txt = Join-Path $srcMod "text"   # Khmer-script subtitle pictures (tools\make_khmer_text.ps1)
    if (Test-Path $txt) {
        New-Item -ItemType Directory -Force (Join-Path $dstMod "text") | Out-Null
        Copy-Item (Join-Path $txt "*.png") (Join-Path $dstMod "text") -Force
        # pictures of lines that no longer exist (or lost their Khmer) would show above the wrong line
        Get-ChildItem (Join-Path $dstMod "text") -Filter *.png | Where-Object { -not (Test-Path (Join-Path $txt $_.Name)) } | Remove-Item -Force
    }
    Copy-Item (Join-Path $srcMod "phrases.tsv") $dstMod -Force
    $core = @(); $counts = @{}
    foreach ($l in Get-Content (Join-Path $srcMod "phrases.tsv") -Encoding UTF8) {
        if ($l -match '^\s*#' -or $l -notmatch "`t") { continue }
        $cat = ($l -split "`t")[0].Trim().ToLower(); $counts[$cat] = 1 + [int]$counts[$cat]
        if ($cat -in 'greet','chat','fear','angry','pain','thanks') { $core += "${cat}_$($counts[$cat]).mp3" }
    }
    foreach ($v in Get-ChildItem (Join-Path $srcMod "voices") -Directory) {
        $lacking = @($core | Where-Object { -not (Test-Path (Join-Path $v.FullName $_)) })
        $dstVoice = Join-Path $dstMod "voices\$($v.Name)"
        if ($lacking.Count -eq 0) {
            New-Item -ItemType Directory -Force $dstVoice | Out-Null
            Copy-Item (Join-Path $v.FullName "*.mp3") $dstVoice -Force
            $ph = Join-Path $v.FullName "phone"   # phone-line copies of the call clips (tools\make_phone_clips.py)
            if (Test-Path $ph) { $dp = Join-Path $dstVoice "phone"; New-Item -ItemType Directory -Force $dp | Out-Null; Copy-Item (Join-Path $ph "*.wav") $dp -Force }
            Write-Host ("  voice {0}: {1} clips" -f $v.Name, (Get-ChildItem $v.FullName -Filter *.mp3).Count)
        } else {
            if (Test-Path $dstVoice) { Remove-Item $dstVoice -Recurse -Force }
            Write-Warning ("voice {0} left out: {1} core lines not made yet" -f $v.Name, $lacking.Count)
        }
    }
    Write-Host "Installed into $scripts" -ForegroundColor Green
    if ($missing.Count -gt 0) {
        Write-Warning ("The mod won't load until these are in '$GtaDir': " + ($missing -join ", "))
    }
}
