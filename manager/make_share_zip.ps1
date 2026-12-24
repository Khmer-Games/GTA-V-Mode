# Makes dist\KhmerVoice_Manager.zip to share with friends.
# Contains: the Manager app, the KhmerVoice mod, the 6 Microsoft Khmer voices, ScriptHookVDotNet Enhanced
# (zlib licence, with its licence files) and a Khmer/English readme.
# NOT included: Script Hook V (its author doesn't allow sharing it), the cloned voices (personal permission
# only), and the live-translation models (personal-use licences, ~1.8 GB).
param([string]$ShvdneDir = (Join-Path $PSScriptRoot "loaders\ScriptHookVDotNet-Enhanced"))
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $here
$stage = Join-Path $root "dist\share\KhmerVoice_Manager"
$zip = Join-Path $root "dist\KhmerVoice_Manager.zip"

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }    # always start clean
& (Join-Path $root "build.ps1")                                  # builds dist\KhmerVoice.dll
& (Join-Path $here "build_manager.ps1") -Out (Join-Path $stage "KhmerVoiceManager.exe")

$mod = Join-Path $stage "mod"
New-Item -ItemType Directory -Force (Join-Path $mod "KhmerVoice\voices") | Out-Null
Copy-Item (Join-Path $root "dist\KhmerVoice.dll") $mod -Force
Copy-Item (Join-Path $root "KhmerVoice.ini") $mod -Force
Copy-Item (Join-Path $root "KhmerVoice\phrases.tsv") (Join-Path $mod "KhmerVoice") -Force
New-Item -ItemType Directory -Force (Join-Path $mod "KhmerVoice\text") | Out-Null
Copy-Item (Join-Path $root "KhmerVoice\text\*.png") (Join-Path $mod "KhmerVoice\text") -Force   # Khmer-script subtitle pictures
foreach ($v in "male_a", "male_b", "male_c", "female_a", "female_b", "female_c") {
    $dst = Join-Path $mod "KhmerVoice\voices\$v"
    New-Item -ItemType Directory -Force $dst | Out-Null
    Copy-Item (Join-Path $root "KhmerVoice\voices\$v\*.mp3") $dst -Force
    $ph = Join-Path $root "KhmerVoice\voices\$v\phone"
    if (Test-Path $ph) { New-Item -ItemType Directory -Force (Join-Path $dst "phone") | Out-Null; Copy-Item (Join-Path $ph "*.wav") (Join-Path $dst "phone") -Force }
}

$ld = Join-Path $stage "loaders\ScriptHookVDotNet-Enhanced"
New-Item -ItemType Directory -Force (Join-Path $ld "Licenses") | Out-Null
foreach ($f in "ScriptHookVDotNet.asi", "ScriptHookVDotNet.ini", "ScriptHookVDotNet2.dll", "ScriptHookVDotNet3.dll", "MinHook.x64.dll") {
    Copy-Item (Join-Path $ShvdneDir $f) $ld -Force
}
Copy-Item (Join-Path $ShvdneDir "Licenses\*") (Join-Path $ld "Licenses") -Force
Copy-Item (Join-Path $here "README_FRIEND.txt") (Join-Path $stage "README.txt") -Force
# App fonts (SIL Open Font License; files unmodified, licence + trademark notes included)
New-Item -ItemType Directory -Force (Join-Path $stage "fonts") | Out-Null
Copy-Item (Join-Path $here "fonts\*") (Join-Path $stage "fonts") -Force

# Safety gate: never ship Script Hook V (not shareable), backups, logs or loaders.
$bad = Get-ChildItem $stage -Recurse -Force | Where-Object {
    $_.Name -in 'ScriptHookV.dll', 'dinput8.dll', 'xinput1_4.dll', 'args.txt', 'NativeTrainer.asi', 'mods_backup' -or $_.Extension -eq '.log' }
if ($bad) { throw "Refusing to package: " + (($bad | ForEach-Object Name) -join ', ') }

# Every shipped voice must have every core line (greet/chat/fear/angry/pain/thanks); report other gaps.
$counts = @{}; $all = @()
foreach ($l in Get-Content (Join-Path $mod "KhmerVoice\phrases.tsv") -Encoding UTF8) {
    if ($l -match '^\s*#' -or $l -notmatch "`t") { continue }
    $cat = ($l -split "`t")[0].Trim().ToLower(); $counts[$cat] = 1 + [int]$counts[$cat]; $all += "${cat}_$($counts[$cat]).mp3"
}
$core = $all | Where-Object { $_ -match '^(greet|chat|fear|angry|pain|thanks)_' }
foreach ($v in Get-ChildItem (Join-Path $mod "KhmerVoice\voices") -Directory) {
    $missCore = @($core | Where-Object { -not (Test-Path (Join-Path $v.FullName $_)) })
    if ($missCore.Count) { throw "Voice $($v.Name) is missing core lines: $($missCore -join ', ')" }
    $miss = @($all | Where-Object { -not (Test-Path (Join-Path $v.FullName $_)) })
    if ($miss.Count) { Write-Warning "Voice $($v.Name): $($miss.Count) extra lines missing (another voice says them)" }
}

if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $stage -DestinationPath $zip
$size = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "Made $zip ($size MB)" -ForegroundColor Green
