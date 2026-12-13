# Daktilo modu doğrulaması: gerçek klavye girişiyle (SendInput, Unicode) yazar, ekran görüntüsü alır ve
# kaydedilen günlüğün içeriğini bayt bayt denetler. Gerçek ayarlara ve günlüklere dokunmaz (geçici klasör + GUNLUKARSIV_SETTINGS).
# Tuşlar yalnızca uygulama penceresi öndeyken gönderilir; değilse betik durur.
# Kullanım: powershell -ExecutionPolicy Bypass -File tests/typewriter-check.ps1 -Exe <GunlukArsiv.exe> [-ScreenshotDir <klasör>]
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [string]$ScreenshotDir = ""
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Threading;
public static class Kb {
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit, Size = 40)] struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEYBDINPUT ki; }
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    const uint KEYUP = 2, UNICODE = 4;
    static void Send(ushort vk, ushort scan, uint flags) {
        var i = new INPUT[2];
        i[0].type = 1; i[0].ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags };
        i[1].type = 1; i[1].ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags | KEYUP };
        SendInput(2, i, Marshal.SizeOf(typeof(INPUT)));
    }
    public static void Key(ushort vk) { Send(vk, 0, 0); Thread.Sleep(40); }
    public static void Chord(ushort mod, ushort vk) {
        var i = new INPUT[4];
        i[0].type = 1; i[0].ki = new KEYBDINPUT { wVk = mod };
        i[1].type = 1; i[1].ki = new KEYBDINPUT { wVk = vk };
        i[2].type = 1; i[2].ki = new KEYBDINPUT { wVk = vk, dwFlags = KEYUP };
        i[3].type = 1; i[3].ki = new KEYBDINPUT { wVk = mod, dwFlags = KEYUP };
        SendInput(4, i, Marshal.SizeOf(typeof(INPUT)));
        Thread.Sleep(60);
    }
    public static void Text(string s, int delay) {
        foreach (var c in s) {
            if (c == '\n') Send(0x0D, 0, 0); else Send(0, c, UNICODE);
            Thread.Sleep(delay);
        }
    }
}
"@

$failures = @()
function Check($name, $condition) {
    if ($condition) { Write-Host "  [OK]   $name" -ForegroundColor Green }
    else { Write-Host "  [HATA] $name" -ForegroundColor Red; $script:failures += $name }
}

function Save-Shot($handle, $name) {
    if (-not $ScreenshotDir) { return }
    $path = Join-Path $ScreenshotDir $name
    $r = New-Object Kb+RECT
    [Kb]::GetWindowRect($handle, [ref]$r) | Out-Null
    $bmp = New-Object System.Drawing.Bitmap(($r.R - $r.L), ($r.B - $r.T))
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    [Kb]::PrintWindow($handle, $hdc, 2) | Out-Null
    $g.ReleaseHdc($hdc); $g.Dispose()
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    Write-Host "  Ekran görüntüsü: $path"
}

# Pencerenin bir bölgesindeki en koyu piksel (0 = siyah, 255 = beyaz). Bölge pencereye göre oranlarla verilir.
function Get-Darkest($handle, [double]$x0, [double]$y0, [double]$x1, [double]$y1) {
    $r = New-Object Kb+RECT
    [Kb]::GetWindowRect($handle, [ref]$r) | Out-Null
    $w = $r.R - $r.L; $hgt = $r.B - $r.T
    $bmp = New-Object System.Drawing.Bitmap($w, $hgt)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $hdc = $g.GetHdc()
    [Kb]::PrintWindow($handle, $hdc, 2) | Out-Null
    $g.ReleaseHdc($hdc); $g.Dispose()
    $min = 255
    for ($y = [int]($y0 * $hgt); $y -lt [int]($y1 * $hgt); $y += 2) {
        for ($x = [int]($x0 * $w); $x -lt [int]($x1 * $w); $x += 2) {
            $c = $bmp.GetPixel($x, $y)
            $v = [int](($c.R + $c.G + $c.B) / 3)
            if ($v -lt $min) { $min = $v }
        }
    }
    $bmp.Dispose()
    return $min
}

function Assert-Foreground($handle) {
    if ([Kb]::GetForegroundWindow() -ne $handle) {
        [Kb]::SetForegroundWindow($handle) | Out-Null
        Start-Sleep -Milliseconds 300
    }
    if ([Kb]::GetForegroundWindow() -ne $handle) {
        throw "Uygulama penceresi önde değil; tuşlar başka pencereye gitmesin diye durduruldu."
    }
}

function Start-App($settings) {
    [System.IO.File]::WriteAllText($settingsPath, ($settings | ConvertTo-Json))
    $p = Start-Process -FilePath $Exe -PassThru
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep -Milliseconds 250
        $p.Refresh()
        if ($p.MainWindowHandle -ne [IntPtr]::Zero) { break }
    }
    Start-Sleep -Milliseconds 1500
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, "Editor")
    $editor = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if ($null -eq $editor) { throw "Yazı alanı bulunamadı." }
    $editor.SetFocus()
    Start-Sleep -Milliseconds 400
    return $p
}

function Stop-App($p) {
    Start-Sleep -Milliseconds 1500   # otomatik kayıt (750 ms) bitsin
    [Kb]::PostMessage($p.MainWindowHandle, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    if (-not $p.WaitForExit(10000)) { $p.Kill(); throw "Uygulama kapanmadı." }
}

function Read-Entry {
    $bytes = [System.IO.File]::ReadAllBytes($todayFile)
    return [System.Text.Encoding]::UTF8.GetString($bytes).Replace("`r`n", "`n")
}

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("GunlukArsivDaktilo-" + [Guid]::NewGuid().ToString("N"))
$journal = Join-Path $work "Gunlukler"
New-Item -ItemType Directory -Force -Path $work | Out-Null
$settingsPath = Join-Path $work "settings.json"
$env:GUNLUKARSIV_SETTINGS = $settingsPath
if ($ScreenshotDir) { New-Item -ItemType Directory -Force -Path $ScreenshotDir | Out-Null }
$today = Get-Date
$todayFile = Join-Path $journal ("{0:yyyy}\{0:MM}\{0:yyyy-MM-dd}.txt" -f $today)
$base = @{ JournalFolder = $journal; Theme = "Light"; Language = "tr"; WindowWidth = 1180; WindowHeight = 760; TypewriterIdleSeconds = 5; StartupAnimation = $false; TypewriterSound = $false }

$line1 = "Bugün sabah erkenden kalktım ve uzun bir yürüyüşe çıktım, hava serin ama güneşliydi."
$line2 = "Öğleden sonra kitap okudum."
$line3 = "ğüşıöçİ ĞÜŞIÖÇ 🙂"
$expected = "$line1`n$line2`n$line3"

try {
    # Kenar çubuğunun üstü (logo, başlık, arama). Daktilo metni (geniş fontlarda bile) buraya ulaşmaz.
    $menuArea = @(0.01, 0.05, 0.22, 0.2)
    Write-Host "1) Daktilo modu açık"
    $settings = $base.Clone(); $settings.TypewriterMode = $true
    $p = Start-App $settings
    $h = $p.MainWindowHandle
    Save-Shot $h "daktilo-0-baslangic.png"

    Assert-Foreground $h
    [Kb]::Text("B", 30)
    Start-Sleep -Milliseconds 250
    Save-Shot $h "daktilo-1-yaklasiyor.png"

    Assert-Foreground $h
    [Kb]::Text($line1.Substring(1), 25)
    Start-Sleep -Milliseconds 400
    Save-Shot $h "daktilo-1b-uzun-satir.png"
    Assert-Foreground $h
    [Kb]::Text("`n" + $line2 + "`n", 25)
    Assert-Foreground $h
    [Kb]::Text($line3, 25)
    Start-Sleep -Milliseconds 700
    Save-Shot $h "daktilo-2-yaziyor.png"
    $editorDark = Get-Darkest $h 0.28 0.25 0.97 0.9
    $sidebarDark = Get-Darkest $h $menuArea[0] $menuArea[1] $menuArea[2] $menuArea[3]
    Write-Host "  Yazarken en koyu piksel: yazı alanı $editorDark, kenar menüsü $sidebarDark"
    Check "Yazarken etkin satır tam net (sisin dışında)" ($editorDark -lt 100)
    Check "Yazarken kenar menüsü gizli" ($sidebarDark -gt 200)

    Start-Sleep -Milliseconds 7000
    Save-Shot $h "daktilo-3-normale-dondu.png"
    Check "Bekleme süresinden sonra kenar menüsü yeniden net" ((Get-Darkest $h $menuArea[0] $menuArea[1] $menuArea[2] $menuArea[3]) -lt 80)

    Assert-Foreground $h
    [Kb]::Text(" ", 30)
    Start-Sleep -Milliseconds 900
    Save-Shot $h "daktilo-4-yeniden.png"
    Assert-Foreground $h
    [Kb]::Key(0x08)            # Backspace: eklenen boşluğu sil (bu da yazma sayılır)
    [Kb]::Key(0x1B)            # Esc: hemen normale dön
    Start-Sleep -Milliseconds 1200
    Save-Shot $h "daktilo-5-esc.png"

    Assert-Foreground $h
    [Kb]::Text(" ", 30)        # yeniden başlat
    [Kb]::Key(0x08)
    Start-Sleep -Milliseconds 700
    Assert-Foreground $h
    [Kb]::Chord(0x11, 0x46)    # Ctrl+F: aramaya geç
    Start-Sleep -Milliseconds 1200
    Check "Ctrl+F ile aramaya geçince görünüm normale döndü" ((Get-Darkest $h $menuArea[0] $menuArea[1] $menuArea[2] $menuArea[3]) -lt 80)
    Stop-App $p

    Check "Uygulama hatasız kapandı" ($p.ExitCode -eq 0)
    Check "Kaydedilen metin birebir aynı (Türkçe karakterler, emoji dahil)" ((Read-Entry) -ceq $expected)

    Write-Host "2) Daktilo modu kapalı"
    $settings = $base.Clone(); $settings.TypewriterMode = $false
    $p = Start-App $settings
    $h = $p.MainWindowHandle
    Assert-Foreground $h
    [Kb]::Key(0x23)            # End
    [Kb]::Text("`nKapalı modda bir satır daha.", 25)
    Start-Sleep -Milliseconds 700
    Save-Shot $h "daktilo-6-kapali.png"
    Stop-App $p
    Check "Kapalıyken de metin doğru kaydedildi" ((Read-Entry) -ceq "$expected`nKapalı modda bir satır daha.")

    Write-Host "3) Bütün yazı silinince normale döner"
    $settings = $base.Clone(); $settings.TypewriterMode = $true
    $p = Start-App $settings
    $h = $p.MainWindowHandle
    Assert-Foreground $h
    [Kb]::Text("Silinecek satır", 25)
    Start-Sleep -Milliseconds 1300
    Save-Shot $h "daktilo-6b-silinecek.png"
    Check "Yazarken menüler gizli" ((Get-Darkest $h $menuArea[0] $menuArea[1] $menuArea[2] $menuArea[3]) -gt 200)
    for ($i = 0; $i -lt 4; $i++) {    # 8 sn ok tuşlarıyla gezin (bekleme süresi 5 sn)
        Assert-Foreground $h
        [Kb]::Key(0x25)            # Sol ok
        Start-Sleep -Milliseconds 2000
    }
    Check "Ok tuşlarıyla gezinirken mod kapanmadı" ((Get-Darkest $h $menuArea[0] $menuArea[1] $menuArea[2] $menuArea[3]) -gt 200)
    Start-Sleep -Milliseconds 6500
    Check "Gezinme bitince bekleme süresinden sonra normale döndü" ((Get-Darkest $h $menuArea[0] $menuArea[1] $menuArea[2] $menuArea[3]) -lt 80)
    Assert-Foreground $h
    [Kb]::Key(0x23)            # End
    [Kb]::Text("!", 30)        # yeniden başlat
    Start-Sleep -Milliseconds 1300
    Assert-Foreground $h
    [Kb]::Chord(0x11, 0x41)    # Ctrl+A
    [Kb]::Key(0x08)            # Backspace: hepsini sil
    Start-Sleep -Milliseconds 1300
    Save-Shot $h "daktilo-7-bos-sayfa.png"
    Check "Bütün yazı silinince görünüm normale döndü" ((Get-Darkest $h $menuArea[0] $menuArea[1] $menuArea[2] $menuArea[3]) -lt 80)
    Assert-Foreground $h
    [Kb]::Key(0x08)            # boş sayfada Backspace modu başlatmamalı
    Start-Sleep -Milliseconds 1300
    Check "Boş sayfada Backspace modu başlatmadı" ((Get-Darkest $h $menuArea[0] $menuArea[1] $menuArea[2] $menuArea[3]) -lt 80)
    Stop-App $p

    Write-Host "4) Odak modunda uzun satır ve çok satır"
    $p = Start-App $settings
    $h = $p.MainWindowHandle
    Assert-Foreground $h
    [Kb]::Key(0x7A)            # F11: odak modu
    Start-Sleep -Milliseconds 800
    Assert-Foreground $h
    [Kb]::Text("Bu çok uzun bir satır, kâğıt sola kaydıkça önceki kelimeler pencerenin kenarına gelmeden yumuşakça kaybolmalı", 20)
    Start-Sleep -Milliseconds 900
    Save-Shot $h "daktilo-8-odak-uzun.png"
    Assert-Foreground $h
    [Kb]::Text("`n" + ((1..12 | ForEach-Object { "Satır $_" }) -join "`n"), 20)
    Start-Sleep -Milliseconds 900
    Save-Shot $h "daktilo-8-odak.png"
    Check "Odak modunda yazarken yazı net" ((Get-Darkest $h 0.3 0.3 0.7 0.7) -lt 100)
    Stop-App $p

    Write-Host "5) Ortadaki hızlı düğmeler ve Esc ipucu"
    $settings = $base.Clone(); $settings.TypewriterMode = $true
    $p = Start-App $settings
    $h = $p.MainWindowHandle
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
    function Find-Id($id) {
        $c = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
        $e = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
        if ($null -eq $e) { throw "$id bulunamadı." }
        return $e
    }
    function Toggle-Id($id) {
        (Find-Id $id).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
        Start-Sleep -Milliseconds 700
        (Find-Id "Editor").SetFocus()
        Start-Sleep -Milliseconds 300
    }
    Save-Shot $h "daktilo-9-dugmeler.png"
    Toggle-Id "TypewriterQuickToggle"          # kapat
    Assert-Foreground $h
    [Kb]::Chord(0x11, 0x23)                    # Ctrl+End
    [Kb]::Text(" kapalı", 30)
    Start-Sleep -Milliseconds 1300
    Check "Ortadaki düğmeyle kapatınca yazarken menüler görünür" ((Get-Darkest $h $menuArea[0] $menuArea[1] $menuArea[2] $menuArea[3]) -lt 80)
    Toggle-Id "TypewriterQuickToggle"          # aç
    Assert-Foreground $h
    [Kb]::Text(" açık", 30)
    Start-Sleep -Milliseconds 2600
    Save-Shot $h "daktilo-9-esc-ipucu.png"
    Check "Ortadaki düğmeyle açınca yazarken menüler gizli" ((Get-Darkest $h $menuArea[0] $menuArea[1] $menuArea[2] $menuArea[3]) -gt 200)
    Check "Daktilo modunda altta Esc ipucu görünür" ((Get-Darkest $h 0.4 0.9 0.6 0.99) -lt 215)
    [Kb]::Key(0x1B)                            # Esc
    Start-Sleep -Milliseconds 1500
    Toggle-Id "ThemeQuickToggle"               # koyu temaya geç
    Start-Sleep -Milliseconds 800
    Save-Shot $h "daktilo-9-koyu.png"
    Check "Ortadaki düğmeyle koyu temaya geçildi" ((Get-Darkest $h 0.94 0.6 0.99 0.8) -lt 80)
    Stop-App $p
    $saved = Get-Content -Raw $settingsPath | ConvertFrom-Json
    Check "Tema ve daktilo modu ayarları kaydedildi" (($saved.Theme -eq "Dark" -or $saved.Theme -eq 2) -and $saved.TypewriterMode)
}
finally {
    if ($p -and -not $p.HasExited) { $p.Kill() }
    Remove-Item -Recurse -Force -LiteralPath $work -ErrorAction SilentlyContinue
}

if ($failures.Count -gt 0) {
    Write-Host "`n$($failures.Count) denetim başarısız." -ForegroundColor Red
    exit 1
}
Write-Host "`nDaktilo modu denetimleri geçti. Görsel sonuç için ekran görüntülerine bakın." -ForegroundColor Green
