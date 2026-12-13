# GunlukArsiv uygulama simgesini (app.ico) ve logo.png dosyasini uretir.
# Windows PowerShell 5.1 veya PowerShell 7 ile calisir (System.Drawing gerekir).
# Kullanim: powershell -ExecutionPolicy Bypass -File scripts/generate-icon.ps1
param(
    [string]$OutDir = (Join-Path $PSScriptRoot "..\src\GunlukArsiv\Assets")
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

function New-RoundedPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = [float]$size

    # Arka plan: yuvarlatilmis kare, indigo gradyan
    $bg = New-RoundedPath (0.04 * $s) (0.04 * $s) (0.92 * $s) (0.92 * $s) (0.22 * $s)
    $rect = New-Object System.Drawing.RectangleF(0, 0, $s, $s)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect,
        [System.Drawing.Color]::FromArgb(255, 99, 112, 240),
        [System.Drawing.Color]::FromArgb(255, 58, 68, 176), 45.0)
    $g.FillPath($brush, $bg)

    # Sayfa
    $page = New-RoundedPath (0.26 * $s) (0.20 * $s) (0.48 * $s) (0.60 * $s) (0.06 * $s)
    $g.FillPath([System.Drawing.Brushes]::White, $page)

    # Satirlar
    $lineBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 160, 168, 235))
    if ($size -ge 24) {
        foreach ($i in 0..2) {
            $ly = (0.40 + 0.11 * $i) * $s
            $lw = if ($i -eq 2) { 0.20 * $s } else { 0.30 * $s }
            $line = New-RoundedPath (0.34 * $s) $ly $lw ([Math]::Max(1.5, 0.045 * $s)) ([Math]::Max(0.7, 0.02 * $s))
            $g.FillPath($lineBrush, $line)
        }
    }

    # Ayrac (bookmark)
    $bm = New-Object System.Drawing.Drawing2D.GraphicsPath
    $bx = 0.56 * $s; $by = 0.20 * $s; $bw = 0.11 * $s; $bh = 0.17 * $s
    $bm.AddPolygon(@(
        (New-Object System.Drawing.PointF($bx, $by)),
        (New-Object System.Drawing.PointF(($bx + $bw), $by)),
        (New-Object System.Drawing.PointF(($bx + $bw), ($by + $bh))),
        (New-Object System.Drawing.PointF(($bx + $bw / 2), ($by + $bh * 0.72))),
        (New-Object System.Drawing.PointF($bx, ($by + $bh)))
    ))
    $bmBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 183, 77))
    $g.FillPath($bmBrush, $bm)

    $g.Dispose()
    return $bmp
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$pngs = @()
foreach ($sz in $sizes) {
    $bmp = New-IconBitmap $sz
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += , $ms.ToArray()
    if ($sz -eq 256) { $bmp.Save((Join-Path $OutDir "logo.png"), [System.Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose()
}

# ICO dosyasi (PNG gomulu girisler)
$icoPath = Join-Path $OutDir "app.ico"
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]; $data = $pngs[$i]
    $dim = if ($sz -ge 256) { 0 } else { $sz }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length); $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($data in $pngs) { $bw.Write($data) }
$bw.Flush(); $bw.Dispose()
Write-Host "Olusturuldu: $icoPath"
