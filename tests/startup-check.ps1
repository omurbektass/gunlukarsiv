# Açılış animasyonu doğrulaması: uygulamayı gerçekten başlatır, pencereyi kare kare yakalar (PrintWindow) ve
# katmanın ilk kareden itibaren tema renginde olduğunu, logonun soldan sağa yazıldığını, sonunda ana arayüzün açıldığını,
# Esc ve yazmaya başlamanın animasyonu bitirdiğini, bugünün günlüğünün yüklendiğini ve otomatik kaydın çalıştığını denetler.
# Gerçek ayarlara ve günlüklere dokunmaz (geçici klasör + GUNLUKARSIV_SETTINGS).
# Kullanım: powershell -ExecutionPolicy Bypass -File tests/startup-check.ps1 -Exe <GunlukArsiv.exe> [-ScreenshotDir <klasör>]
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$ScreenshotDir = ""
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
public static class Shot {
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit, Size = 40)] struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEYBDINPUT ki; }
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    public static bool IsCloaked(IntPtr h) { int v; return DwmGetWindowAttribute(h, 14, out v, 4) == 0 && v != 0; }
    public static void Key(ushort vk, ushort scan, uint flags) {
        var i = new INPUT[2];
        i[0].type = 1; i[0].ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags };
        i[1].type = 1; i[1].ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags | 2 };
        SendInput(2, i, Marshal.SizeOf(typeof(INPUT)));
    }
    public static void Char(char c) { Key(0, c, 4); }
    public static Bitmap Capture(IntPtr h) {
        RECT r; GetWindowRect(h, out r);
        var bmp = new Bitmap(Math.Max(1, r.R - r.L), Math.Max(1, r.B - r.T), PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp)) { var hdc = g.GetHdc(); PrintWindow(h, hdc, 2); g.ReleaseHdc(hdc); }
        return bmp;
    }
    // Bölgedeki en koyu / en açık parlaklık (0-255); bölge pencereye göre oranlarla.
    public static int[] Range(Bitmap b, double x0, double y0, double x1, double y1) {
        var rect = new Rectangle((int)(x0 * b.Width), (int)(y0 * b.Height), Math.Max(1, (int)((x1 - x0) * b.Width)), Math.Max(1, (int)((y1 - y0) * b.Height)));
        var data = b.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var buf = new byte[data.Stride * rect.Height];
        Marshal.Copy(data.Scan0, buf, 0, buf.Length);
        b.UnlockBits(data);
        int min = 255, max = 0;
        for (int y = 0; y < rect.Height; y++) for (int x = 0; x < rect.Width; x++) {
            int o = y * data.Stride + x * 4; int v = (buf[o] + buf[o + 1] + buf[o + 2]) / 3;
            if (v < min) min = v; if (v > max) max = v;
        }
        return new[] { min, max };
    }
}
"@

$failures = @()
function Check($name, $condition) {
    if ($condition) { Write-Host "  [OK]   $name" -ForegroundColor Green }
    else { Write-Host "  [HATA] $name" -ForegroundColor Red; $script:failures += $name }
}

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("GunlukArsivAcilis-" + [Guid]::NewGuid().ToString("N"))
$journal = Join-Path $work "Gunlukler"
$today = Get-Date
$todayDir = Join-Path $journal ($today.ToString("yyyy") + "\" + $today.ToString("MM"))
$todayFile = Join-Path $todayDir ($today.ToString("yyyy-MM-dd") + ".txt")
New-Item -ItemType Directory -Force -Path $todayDir | Out-Null
$settingsPath = Join-Path $work "settings.json"
$env:GUNLUKARSIV_SETTINGS = $settingsPath
$seed = "Bugünün günlüğü: açılış denemesi"
$p = $null

# Bölgeler (pencereye göre): kenar menüsü yazıları, logonun sol ve sağ kısmı.
$sidebar = @(0.01, 0.1, 0.22, 0.35)
$logoLeft = @(0.27, 0.36, 0.40, 0.56)
$logoRight = @(0.60, 0.36, 0.74, 0.56)

function Start-App($theme, $animation, $motion) {
    [System.IO.File]::WriteAllText($todayFile, $seed, (New-Object System.Text.UTF8Encoding($false)))
    $s = @{ JournalFolder = $journal; Theme = $theme; Language = "tr"; WindowWidth = 1180; WindowHeight = 760; StartupAnimation = $animation }
    [System.IO.File]::WriteAllText($settingsPath, ($s | ConvertTo-Json))
    $env:GUNLUKARSIV_STARTUP_MOTION = $motion
    $proc = Start-Process -FilePath $Exe -PassThru
    for ($i = 0; $i -lt 400; $i++) {
        Start-Sleep -Milliseconds 15
        $proc.Refresh()
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) { break }
    }
    return $proc
}

function Stop-App($proc) {
    Start-Sleep -Milliseconds 1200
    [Shot]::PostMessage($proc.MainWindowHandle, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    if (-not $proc.WaitForExit(10000)) { $proc.Kill(); throw "Uygulama kapanmadı." }
}

# Pencereyi süre boyunca kare kare yakalar; her kare için bölge ölçümleri ve isteğe bağlı görüntü.
function Record($proc, $ms, $prefix, [scriptblock]$onFrame) {
    $frames = @()
    $script:cloaked = 0
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $n = 0
    while ($clock.ElapsedMilliseconds -lt $ms) {
        if ([Shot]::IsCloaked($proc.MainWindowHandle)) { $script:cloaked++; Start-Sleep -Milliseconds 5; continue }   # kullanıcı henüz hiçbir şey görmüyor
        $bmp = [Shot]::Capture($proc.MainWindowHandle)
        $f = [pscustomobject]@{
            T = $clock.ElapsedMilliseconds
            Side = [Shot]::Range($bmp, $sidebar[0], $sidebar[1], $sidebar[2], $sidebar[3])
            Left = [Shot]::Range($bmp, $logoLeft[0], $logoLeft[1], $logoLeft[2], $logoLeft[3])
            Right = [Shot]::Range($bmp, $logoRight[0], $logoRight[1], $logoRight[2], $logoRight[3])
            Body = [Shot]::Range($bmp, 0.02, 0.10, 0.98, 0.95)
        }
        if ($ScreenshotDir -and ($n % 3 -eq 0)) { $bmp.Save((Join-Path $ScreenshotDir ("{0}-{1:D2}-{2}ms.png" -f $prefix, $n, $f.T)), [System.Drawing.Imaging.ImageFormat]::Png) }
        $bmp.Dispose()
        $frames += $f
        if ($onFrame) { & $onFrame $f }
        $n++
    }
    return $frames
}

function Read-Editor($proc) {
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($proc.MainWindowHandle)
    $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, "Editor")
    $e = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
    return $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
}

function First($frames, [scriptblock]$cond) { $x = $frames | Where-Object $cond | Select-Object -First 1; if ($x) { $x.T } else { -1 } }

try {
    if ($ScreenshotDir) { New-Item -ItemType Directory -Force -Path $ScreenshotDir | Out-Null }

    foreach ($theme in "Light", "Dark") {
        Write-Host "1) $theme tema, animasyon açık"
        $p = Start-App $theme $true "full"
        $frames = Record $p 3600 "acilis-$theme"
        $light = $theme -eq "Light"
        $first = $frames[0]
        if ($light) {
            Check "$theme`: ilk kareden itibaren katman arayüzü örtüyor" ($first.Side[0] -gt 200)
        } else {
            Check "$theme`: ilk karede beyaz parlama yok (en açık piksel $($first.Body[1]))" ($first.Body[1] -lt 120)
            Check "$theme`: ilk kareden itibaren katman arayüzü örtüyor" ($first.Side[1] -lt 60)
        }
        # Yazı mürekkebi: açık temada koyu, koyu temada açık piksel.
        $ink = if ($light) { { param($r) $r[0] -lt 90 } } else { { param($r) $r[1] -gt 170 } }
        $leftAt = First $frames { & $ink $_.Left }
        $rightAt = First $frames { & $ink $_.Right }
        Write-Host "    logonun solu $leftAt ms, sağı $rightAt ms'de göründü"
        Check "$theme`: logo soldan sağa yazıldı" ($leftAt -ge 0 -and $rightAt -gt $leftAt)
        $covered = if ($light) { { param($f) $f.Side[0] -gt 200 } } else { { param($f) $f.Side[1] -lt 60 } }
        Check "$theme`: logo tamamlanırken arayüz hâlâ örtülü" (($frames | Where-Object { (& $ink $_.Right) -and (& $covered $_) }).Count -gt 0)
        $last = $frames[-1]
        Check "$theme`: animasyondan sonra ana arayüz açıldı" (-not (& $covered $last))
        if ($light) {
            Check "$theme`: geçişte hiçbir karede siyah parlama yok" ((($frames | ForEach-Object { $_.Body[1] }) | Measure-Object -Minimum).Minimum -gt 200)
        } else {
            Check "$theme`: geçişte hiçbir karede beyaz parlama yok" ((($frames | Where-Object { & $covered $_ } | ForEach-Object { $_.Body[0] }) | Measure-Object -Minimum).Minimum -lt 60)
        }
        Check "$theme`: bugünün günlüğü yüklendi" ((Read-Editor $p) -eq $seed)
        Stop-App $p
    }

    Write-Host "2) Animasyon kapalı"
    $p = Start-App "Light" $false "full"
    $frames = Record $p 900 "kapali"
    Check "Kapalıyken arayüz hemen görünür" ((First $frames { $_.Side[0] -lt 80 }) -ge 0 -and (First $frames { $_.Side[0] -lt 80 }) -lt 700)
    Stop-App $p

    Write-Host "3) Esc ile atlama"
    $p = Start-App "Light" $true "full"
    $script:sent = $false
    $frames = Record $p 1500 "esc" {
        param($f)
        if (-not $script:sent -and $f.T -gt 450) {
            [Shot]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
            [Shot]::Key(0x1B, 0, 0); $script:sent = $true; $script:escAt = $f.T
        }
    }
    $openAt = First $frames { $_.Side[0] -lt 80 }
    Write-Host "    Esc $($script:escAt) ms, arayüz $openAt ms"
    Check "Esc sonrası arayüz 600 ms içinde açıldı (tam animasyon ~2350 ms)" ($openAt -gt 0 -and ($openAt - $script:escAt) -lt 600)
    Check "Esc günlüğü değiştirmedi" ((Read-Editor $p) -eq $seed)
    Stop-App $p

    Write-Host "4) Animasyon sırasında yazmaya başlama ve otomatik kayıt"
    $p = Start-App "Light" $true "full"
    $script:sent = $false
    $frames = Record $p 1500 "yaz" {
        param($f)
        if (-not $script:sent -and $f.T -gt 500) {
            [Shot]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
            [Shot]::Char([char]'!'); $script:sent = $true
        }
    }
    Check "Yazmaya başlayınca animasyon bitti" ((First $frames { $_.Side[0] -lt 80 }) -gt 0)
    Start-Sleep -Milliseconds 1500
    $saved = [System.IO.File]::ReadAllText($todayFile)
    Check "Yazılan karakter günlüğe eklendi ve otomatik kaydedildi" ($saved -eq ($seed + "!"))
    Stop-App $p

    Write-Host "5) Hareket azaltma"
    $p = Start-App "Light" $true "reduced"
    $frames = Record $p 1800 "azaltilmis"
    $logoAt = First $frames { $_.Left[0] -lt 90 -and $_.Right[0] -lt 90 }
    Check "Hareket azaltmada logo bütün hâlde belirdi" ($logoAt -ge 0)
    Check "Hareket azaltmada arayüz kısa sürede açıldı" ((First $frames { $_.Side[0] -lt 80 }) -gt 0)
    Stop-App $p
}
finally {
    if ($p -and -not $p.HasExited) { $p.Kill() }
    Remove-Item Env:\GUNLUKARSIV_STARTUP_MOTION -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force -LiteralPath $work -ErrorAction SilentlyContinue
}

if ($failures.Count -gt 0) {
    Write-Host "`n$($failures.Count) denetim başarısız." -ForegroundColor Red
    exit 1
}
Write-Host "`nAçılış animasyonu denetimleri geçti." -ForegroundColor Green
