# Renders the Khmer text of every line in KhmerVoice\phrases.tsv to a picture, for Khmer-script subtitles in the game
# (the game's own fonts have no Khmer letters). Writes KhmerVoice\text\<category>_<n>.png: white Khmer text with a
# black outline on a soft dark box, in Koh Santepheap Bold (SIL Open Font Licence).
# The text is laid out by Microsoft Edge (or Google Chrome) run hidden: its HarfBuzz shaper uses the font's own Khmer
# tables and its ICU line breaker knows Khmer words. (Windows' GDI swaps Koh Santepheap for Khmer UI, and WPF places
# Khmer subscripts wrongly.) Nothing is downloaded: the font is the installed .ttf file.
# Run after editing phrases.tsv:   powershell -ExecutionPolicy Bypass -File tools\make_khmer_text.ps1
param([string]$FontFile = "", [int]$Size = 56, [int]$MaxWidth = 1500, [int]$Jobs = 4)
$ErrorActionPreference = "Stop"

if (-not $FontFile) {
    foreach ($d in @((Join-Path $env:LOCALAPPDATA "Microsoft\Windows\Fonts"), (Join-Path $env:WINDIR "Fonts"))) {
        $f = Join-Path $d "KohSantepheap-Bold.ttf"
        if (Test-Path $f) { $FontFile = $f; break }
    }
}
if (-not $FontFile -or -not (Test-Path $FontFile)) { throw "KohSantepheap-Bold.ttf not found: install Koh Santepheap (Google Fonts) or pass -FontFile." }
$browser = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
             "$env:ProgramFiles\Google\Chrome\Application\chrome.exe", "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe") |
           Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $browser) { throw "Microsoft Edge or Google Chrome is needed to lay out the Khmer text." }

Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class KhmerTextPicture
{
    const int Scale = 2, Outline = 3, Radius = 14;

    /// <summary>shot: the browser's picture at 2x, white text on a box of colour (0,0,1) on pure black.
    /// Writes the final picture: the box cut out, halved, outlined and laid on a rounded dark box.</summary>
    public static Size Finish(string shot, string file)
    {
        byte[] mask; int w, h;
        using (var src = new Bitmap(shot))
        {
            var d = src.LockBits(new Rectangle(0, 0, src.Width, src.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var px = new byte[d.Stride * src.Height];
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            src.UnlockBits(d);
            // everything that isn't the page's pure black: the text's box plus any letter reaching past it
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
            for (int y = 0; y < src.Height; y++)
                for (int x = 0; x < src.Width; x++)
                {
                    int i = y * d.Stride + x * 4;
                    if (px[i] == 0 && px[i + 1] == 0 && px[i + 2] == 0) continue;
                    if (x < x0) x0 = x;
                    if (x > x1) x1 = x;
                    if (y < y0) y0 = y;
                    if (y > y1) y1 = y;
                }
            if (x1 < 0) throw new Exception("empty picture: " + shot);
            if (x1 >= src.Width - 2 || y1 >= src.Height - 2) throw new Exception("text cut off at the window edge: " + shot);
            int cw = (x1 - x0 + 1 + Scale - 1) / Scale * Scale, ch = (y1 - y0 + 1 + Scale - 1) / Scale * Scale;
            w = cw / Scale; h = ch / Scale;
            mask = new byte[w * h];
            // halve: the mean of each 2x2 block of the green channel (= text coverage; the box's blue 1 is ignored)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int sum = 0;
                    for (int dy = 0; dy < Scale; dy++)
                        for (int dx = 0; dx < Scale; dx++)
                        {
                            int sx = x0 + x * Scale + dx, sy = y0 + y * Scale + dy;
                            if (sx >= src.Width || sy >= src.Height) continue;
                            sum += px[sy * d.Stride + sx * 4 + 1];
                        }
                    mask[y * w + x] = (byte)(sum / (Scale * Scale));
                }
        }
        byte[] outline = Dilate(mask, w, h, Outline);
        using (var outBmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(outBmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var path = Rounded(new Rectangle(0, 0, w - 1, h - 1), Radius))
                using (var br = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                    g.FillPath(br, path);
            }
            Compose(outBmp, mask, outline);
            outBmp.Save(file, ImageFormat.Png);
        }
        return new Size(w, h);
    }

    static byte[] Dilate(byte[] m, int w, int h, int r)
    {
        var o = new byte[m.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int best = 0;
                for (int dy = -r; dy <= r; dy++)
                {
                    int yy = y + dy; if (yy < 0 || yy >= h) continue;
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (dx * dx + dy * dy > r * r + r) continue;
                        int xx = x + dx; if (xx < 0 || xx >= w) continue;
                        int v = m[yy * w + xx]; if (v > best) best = v;
                    }
                }
                o[y * w + x] = (byte)best;
            }
        return o;
    }

    /// <summary>box (already drawn) + black outline + white text, "over" blending in straight alpha.</summary>
    static void Compose(Bitmap b, byte[] text, byte[] outline)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var px = new byte[d.Stride * b.Height];
        Marshal.Copy(d.Scan0, px, 0, px.Length);
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
            {
                int i = y * d.Stride + x * 4, k = y * b.Width + x;
                float a = px[i + 3] / 255f, c = px[i] / 255f;              // grey: B = G = R
                float oa = outline[k] / 255f;                               // black outline over it
                float na = oa + a * (1 - oa);
                float nc = na > 0 ? (c * a * (1 - oa)) / na : 0;
                float ta = text[k] / 255f;                                  // white text over that
                float fa = ta + na * (1 - ta);
                float fc = fa > 0 ? (ta + nc * na * (1 - ta)) / fa : 0;
                byte v = (byte)Math.Round(fc * 255);
                px[i] = px[i + 1] = px[i + 2] = v;
                px[i + 3] = (byte)Math.Round(fa * 255);
            }
        Marshal.Copy(px, 0, d.Scan0, px.Length);
        b.UnlockBits(d);
    }

    static GraphicsPath Rounded(Rectangle r, int rad)
    {
        var p = new GraphicsPath();
        int d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
"@

$root = Split-Path -Parent $PSScriptRoot
$tsv = Join-Path $root "KhmerVoice\phrases.tsv"
$out = Join-Path $root "KhmerVoice\text"
New-Item -ItemType Directory -Force $out | Out-Null
$work = Join-Path ([IO.Path]::GetTempPath()) ("khmer-text-" + $PID)
New-Item -ItemType Directory -Force $work | Out-Null
$fontUrl = "file:///" + ($FontFile -replace '\\', '/')
$utf8 = New-Object Text.UTF8Encoding($false)

# 1. one small page per line
$items = New-Object System.Collections.ArrayList
$counts = @{}; $keep = @{}
foreach ($line in [IO.File]::ReadAllLines($tsv, [Text.Encoding]::UTF8)) {
    if ($line.Trim().Length -eq 0 -or $line.TrimStart().StartsWith("#")) { continue }
    $parts = $line -split "`t"
    if ($parts.Count -lt 2) { continue }
    $cat = $parts[0].Trim().ToLowerInvariant(); $km = $parts[1].Trim()
    $counts[$cat] = 1 + [int]$counts[$cat]
    $name = "{0}_{1}" -f $cat, $counts[$cat]
    if ($km.Length -eq 0) { continue }   # no Khmer: no picture (an old one is deleted below)
    $keep["$name.png"] = $true
    $safe = [Net.WebUtility]::HtmlEncode($km)
    $html = "<!DOCTYPE html><html lang=""km""><head><meta charset=""utf-8""><style>" +
            "@font-face { font-family: KS; src: url('$fontUrl'); font-weight: 700; font-display: block; }" +
            "html, body { margin: 0; background: #000; }" +
            "#t { display: inline-block; max-width: ${MaxWidth}px; padding: 14px 26px; background: rgb(0,0,1); color: #fff;" +
            " font: 700 ${Size}px/1.6 KS; text-align: center; overflow-wrap: anywhere; }" +
            "</style></head><body><div id=""t"">$safe</div></body></html>"
    $page = Join-Path $work "$name.html"
    [IO.File]::WriteAllText($page, $html, $utf8)
    [void]$items.Add([pscustomobject]@{ Name = $name; Page = $page; Shot = (Join-Path $work "$name.shot.png") })
}

# 2. the browser draws them, a few at a time (each with its own empty profile)
$winW = $MaxWidth + 100; $winH = 600
$running = New-Object System.Collections.ArrayList
$slot = 0
foreach ($it in $items) {
    while ($running.Count -ge $Jobs) {
        Start-Sleep -Milliseconds 150
        foreach ($r in @($running)) { if ($r.Proc.HasExited) { [void]$running.Remove($r) } }
    }
    $free = 0..($Jobs - 1) | Where-Object { $s = $_; -not ($running | Where-Object { $_.Slot -eq $s }) } | Select-Object -First 1
    $prof = Join-Path $work ("profile" + $free)
    $bargs = @("--headless=new", "--disable-gpu", "--disable-lcd-text", "--hide-scrollbars", "--no-first-run", "--no-default-browser-check",
               "--disable-extensions", "--disable-sync", "--allow-file-access-from-files", "--force-device-scale-factor=2",
               "--window-size=$winW,$winH", "--virtual-time-budget=3000", "--user-data-dir=$prof", "--screenshot=$($it.Shot)",
               ("file:///" + ($it.Page -replace '\\', '/')))
    $p = Start-Process $browser -ArgumentList $bargs -PassThru -WindowStyle Hidden
    [void]$running.Add([pscustomobject]@{ Proc = $p; Slot = $free })
}
foreach ($r in $running) { if (-not $r.Proc.WaitForExit(60000)) { Stop-Process -Id $r.Proc.Id -Force } }

# 3. cut out, outline, box
$made = 0; $tall = 0; $heights = @{}
foreach ($it in $items) {
    if (-not (Test-Path $it.Shot)) { throw "The browser made no picture for $($it.Name)." }
    $sz = [KhmerTextPicture]::Finish($it.Shot, (Join-Path $out "$($it.Name).png"))
    $heights[$sz.Height] = 1 + [int]$heights[$sz.Height]
    $made++
}
# pictures of lines that no longer exist
foreach ($f in Get-ChildItem $out -Filter *.png) { if (-not $keep.ContainsKey($f.Name)) { Remove-Item $f.FullName -Force } }
Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
Write-Host ("Made $made Khmer text pictures in $out (Koh Santepheap). Heights: " + (($heights.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name) px x$($_.Value)" }) -join ", "))
